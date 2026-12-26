namespace PVZGodotZP.Core;

/// <summary>R148 P48 IsValidCobCannonSpotHelper (Plant.cpp 2326): the clicked left cell and
/// its right neighbour must both hold KERNEL_PULT, both have the same pot status, and neither
/// may have a pumpkin. Data UpgradeFrom=KERNEL_PULT + UpgradePartnerOffsetX=1 selects this.</summary>
public static class CobCannonRules
{
    public static bool CanUpgrade(bool leftIsKernelPult, bool rightIsKernelPult,
        bool leftHasPumpkin, bool rightHasPumpkin, bool leftHasPot, bool rightHasPot) =>
        leftIsKernelPult && rightIsKernelPult && !leftHasPumpkin && !rightHasPumpkin && leftHasPot == rightHasPot;
}
