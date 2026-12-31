namespace PVZGodotZP.Core;

/// <summary>R148 P48 IsValidCobCannonSpotHelper (Plant.cpp 2326): the clicked left cell and
/// its right neighbour must both hold KERNEL_PULT, both have the same pot status, and neither
/// may have a pumpkin. Data UpgradeFrom=KERNEL_PULT + UpgradePartnerOffsetX=1 selects this.</summary>
public static class CobCannonRules
{
    public static bool CanUpgrade(bool leftIsKernelPult, bool rightIsKernelPult,
        bool leftHasPumpkin, bool rightHasPumpkin, bool leftHasPot, bool rightHasPot) =>
        leftIsKernelPult && rightIsKernelPult && !leftHasPumpkin && !rightHasPumpkin && leftHasPot == rightHasPot;

    // v1.1.3 V113-03: 1051 CobCannonFire (Plant.cpp 4505-4519) starts anim_shooting exactly
    // once; UpdateShooting (3238-3434) only decrements mShootingCounter, calls Plant::Fire at
    // ==1 and switches to ARMING/anim_unarmed_idle after loopCount>0. The generic Shot-event
    // PlayShoot fallback (used when ActorDefinition.Shoot is null) must not run for a Cob.
    public static bool MayPlayGenericShotAnimation(bool hasCobCannonComponent, bool hasShootDefinition) =>
        !hasCobCannonComponent && !hasShootDefinition;

    // v1.1.3 V113-04: TodScaleRotateTransformMatrix (TodCommon.cpp 661-672) is
    // counter-clockwise for positive radians in the y-down board space; Godot's
    // DrawSetTransform positive rotation is clockwise. 1051 COBBIG uses mRotation=+PI/2 at
    // launch and -PI/2 after the target teleport (Projectile.cpp 103-108, 499-507), drawn via
    // that matrix (1058-1062). Negate for the Godot draw angle.
    public static float DrawRotationFromSource(float sourceRotationRadians) => -sourceRotationRadians;

    // v1.1.3 V113-05: 1051 CursorObject::Update (CursorObject.cpp 61-62) puts the cursor
    // origin at mouse+(-25,-35); GameObject::BeginDraw translates by it (GameObject.cpp
    // 17-24); CursorObject::Draw 208 draws IMAGE_COBCANNON_TARGET cel 0 at (-11,+7). The
    // cel's top-left is therefore mouse+(-36,-28).
    public const int CursorBaseOffsetX = -25;
    public const int CursorBaseOffsetY = -35;
    public const int TargetCelOffsetX = -11;
    public const int TargetCelOffsetY = 7;
    public const int TargetTopLeftOffsetX = CursorBaseOffsetX + TargetCelOffsetX; // -36
    public const int TargetTopLeftOffsetY = CursorBaseOffsetY + TargetCelOffsetY; // -28
}
