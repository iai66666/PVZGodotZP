using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;
public sealed class SurvivalEndlessPricingR155Tests
{
    [Fact] public void Adventure_NeverUsesEndlessPricing_EvenForUpgrades()
    {
        Assert.Equal(200, SurvivalEndlessPricing.GetCurrentPlantCost(200,true,false,7));
        Assert.Equal(100, SurvivalEndlessPricing.GetCurrentPlantCost(100,false,false,3));
    }
    [Fact] public void SurvivalEndless_OnlyUpgradePlantsAccelerateBy50PerAlreadyPlanted()
    {
        Assert.True(SurvivalEndlessPricing.UsesAcceleratedPricing(true,true));
        Assert.Equal(200, SurvivalEndlessPricing.GetCurrentPlantCost(200,true,true,0));
        Assert.Equal(350, SurvivalEndlessPricing.GetCurrentPlantCost(200,true,true,3));
        Assert.Equal(100, SurvivalEndlessPricing.GetCurrentPlantCost(100,false,true,9));
    }
}
