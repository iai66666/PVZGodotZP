using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

public partial class ZenGardenScene
{
    /// <summary>ZenGarden::DoFeedingTool (Z:996-1055) - the animation-completion effects and the
    /// Zen tutorial fertilizer tail. Position is the tool item's content pixel position.
    /// (Original naming maps water/fertilizer to PlantWatered/PlantFertilized and
    /// bug spray/phonograph to PlantFulfillNeed.)</summary>
    private void ApplyFeedingTool(int x, int y, ZenTool tool, bool goldWatering = false)
    {
        if (goldWatering)
        {
            foreach (var v in _views.ToArray())
            {
                var potted = GetPlant(v.Index);
                if (potted == null) continue;
                if (!ZenGardenRules.IsInGoldWateringCanRange(x, y, v.PixelX, v.PixelY)) continue;
                if (ZenGardenRules.GetPlantsNeed(potted, _clock) == PottedPlantNeed.Water)
                    WaterPlant(v);
            }
            return;
        }
        if (!ZenGardenGrid.TryPixelToGrid(_garden, x, y, out var gx, out var gy)) return;
        var view = FindViewAtGrid(gx, gy);
        if (view == null) return;
        var plant = GetPlant(view.Index);
        if (plant == null) return;
        var need = ZenGardenRules.GetPlantsNeed(plant, _clock);
        if (need == PottedPlantNeed.Water && tool == ZenTool.WateringCan)
            WaterPlant(view);
        else if (need == PottedPlantNeed.Fertilizer && tool == ZenTool.Fertilizer)
            FertilizePlant(view);
        else if (need == PottedPlantNeed.BugSpray && tool == ZenTool.BugSpray)
            FulfillNeedPlant(view);
        else if (need == PottedPlantNeed.Phonograph && tool == ZenTool.Phonograph)
            FulfillNeedPlant(view);

        if (_tutorialMode && _tutorialState == ZenTutorialState.FertilizePlants && tool == ZenTool.Fertilizer)
            TutorialAfterFertilizerTool();
    }

    private void WaterPlant(ZenPlantView view)
    {
        var plant = GetPlant(view.Index);
        if (plant == null) return;
        var outcome = ZenGardenRules.Watered(plant, _clock, _rng, _tutorialState);
        // ZenGarden.cpp:595-596 PlantWatered: FOLEY_SPAWN_SUN then AddCoin(silver). No plant_water.
        PlayZenFoley("spawn_sun", "PlantWatered");
        SpawnCoins(outcome.Coins);
        if (outcome.NextTutorialState != _tutorialState)
        {
            _tutorialState = outcome.NextTutorialState;
            GD.Print($"ZEN tutorial state={(int)_tutorialState} after first valid water");
        }
        if (!string.IsNullOrEmpty(outcome.AdviceKey))
            ShowAdvice(outcome.AdviceKey!, ticks: 1500); // MESSAGE_STYLE_ZEN_GARDEN_LONG
        Persist();
        GD.Print($"ZEN water index={view.Index} timesFed={outcome.TimesFed} span={outcome.TimeSpan} need={outcome.Need}");
    }

    private void FertilizePlant(ZenPlantView view)
    {
        var plant = GetPlant(view.Index);
        if (plant == null) return;
        var outcome = ZenGardenRules.Fertilized(plant, _clock);
        // ZenGarden.cpp:546-554 PlantFertilized: loadingbar_flower on Sprout->Small, otherwise
        // FOLEY_PLANTGROW; then FOLEY_SPAWN_SUN unconditionally; then AddCoin(s).
        if (outcome.ReplayPlacement)
        {
            // Sprout -> Small: ZenGarden::PlantFertilized removes/re-places the plant; the
            // fresh view starts with StateCountdown=0 (the small final pose).
            Persist();
            RecreateView(view.Index);
            PlaySfx("loadingbar_flower.ogg");
        }
        else
        {
            view.Runtime.StateCountdown = outcome.StateCountdown;
            PlayZenFoley("plantgrow", "PlantFertilized");
            Persist();
        }
        PlayZenFoley("spawn_sun", "PlantFertilized");
        SpawnCoins(outcome.Coins);
        GD.Print($"ZEN fertilize index={view.Index} age {outcome.PreviousAge}->{outcome.NewAge} coins={outcome.Coins.Count}");
    }

    private void FulfillNeedPlant(ZenPlantView view)
    {
        var plant = GetPlant(view.Index);
        if (plant == null) return;
        var outcome = ZenGardenRules.FulfillNeed(plant, _clock);
        // ZenGarden.cpp:585-587 PlantFulfillNeed: FOLEY_PRIZE, FOLEY_SPAWN_SUN, then AddCoin(s).
        PlayZenFoley("prize", "PlantFulfillNeed");
        PlayZenFoley("spawn_sun", "PlantFulfillNeed");
        SpawnCoins(outcome.Coins);
        Persist();
        GD.Print($"ZEN fulfill need index={view.Index} coins={outcome.Coins.Count}");
    }

    private void RecreateView(int index)
    {
        var position = -1;
        for (var i = 0; i < _views.Count; i++)
            if (_views[i].Index == index) { position = i; break; }
        if (position < 0) return;
        DestroyView(_views[position]);
        var plant = GetPlant(index);
        if (plant == null) { _views.RemoveAt(position); return; }
        _views[position] = CreateView(index, plant);
    }
}
