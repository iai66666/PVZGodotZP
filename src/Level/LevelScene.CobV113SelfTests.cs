using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>v1.1.3 task v113-cob (V113-03/04/05) pure assertions: Cob firing clip single-start
/// contract, COBBIG source-rotation sign convention and the original cursor-base reticle offset.
/// Live 100 Hz frame behaviour is verified by the isolated true-1x frame probe.</summary>
public partial class LevelScene
{
    private void RunCobV113SelfTests()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        catalog.TryGetByLegacyId("COB_CANNON", out var cobDef);
        var cobPart = cobDef?.FindComponent("cobCannon");
        Check("v1.1.3 V113-03 Cob data: no ShootDefinition, cobCannon component, visual Shoot=anim_shooting, fireCounter206/charge15/fire42@12fps",
            cobDef is not null && cobDef.HasComponent("cobCannon") && cobDef.Shoot is null &&
            cobDef.Reanim?.Shoot == "anim_shooting" && cobPart is not null &&
            cobPart.GetInt("fireCounter", 0) == 206 && cobPart.GetInt("chargeFrames", 0) == 15 &&
            cobPart.GetInt("fireFrames", 0) == 42 &&
            MathF.Abs(cobPart.GetFloat("fireRateFps", 0f) - 12f) < 1e-6f);
        Check("v1.1.3 V113-03 OnShot contract: Cob never runs the generic PlayShoot fallback; no-contract plants keep it; contract shooters unchanged",
            !CobCannonRules.MayPlayGenericShotAnimation(true, false) &&
            !CobCannonRules.MayPlayGenericShotAnimation(true, true) &&
            !CobCannonRules.MayPlayGenericShotAnimation(false, true) &&
            CobCannonRules.MayPlayGenericShotAnimation(false, false));
        if (cobDef is not null && cobPart is not null)
        {
            var comp = new CobCannonComponent(cobPart, cobDef, catalog);
            Check("v1.1.3 V113-03 Cob clip mapping: ARMING anim_unarmed_idle / LOADING anim_charge / READY anim_idle / FIRING anim_shooting; reload 3000",
                comp.AnimationForState(CobCannonComponent.StateArming) == "anim_unarmed_idle" &&
                comp.AnimationForState(CobCannonComponent.StateLoading) == "anim_charge" &&
                comp.AnimationForState(CobCannonComponent.StateReady) == "anim_idle" &&
                comp.AnimationForState(CobCannonComponent.StateFiring) == "anim_shooting" &&
                comp.ReloadTicks == 3000 && comp.ArmingTicks == 500);
        }
        var cobProjDef = catalog.GetProjectile("COBBIG");
        Check("v1.1.3 V113-04 COBBIG data: lobbed, damage 300, LobbedRotationStart=+PI/2, rotation speed 0 (1051 Projectile.cpp 103-108, 625-635)",
            cobProjDef.Family == ProjectileFamily.CobBig &&
            cobProjDef.Motion == ProjectileMotionKind.Lobbed && cobProjDef.Damage == 300 &&
            MathF.Abs(cobProjDef.LobbedRotationStart - MathF.PI / 2f) < 1e-5f &&
            cobProjDef.LobbedRotationSpeedMin == 0f && cobProjDef.LobbedRotationSpeedMax == 0f);
        Check("v1.1.3 V113-04 draw rotation mapping negates the source angle (Tod matrix CCW vs Godot DrawSetTransform CW)",
            MathF.Abs(CobCannonRules.DrawRotationFromSource(MathF.PI / 2f) + MathF.PI / 2f) < 1e-6f &&
            MathF.Abs(CobCannonRules.DrawRotationFromSource(-MathF.PI / 2f) - MathF.PI / 2f) < 1e-6f);
        var cob = new CobBigProjectile(0x7C01, cobProjDef, 100f, 200f, 2, 0.001f, 300, 267f, false,
            (DamageRangeFlags)127, -8f, cobProjDef.LobbedRotationStart, 500f, 3, TerrainKind.Day, 5);
        Check("v1.1.3 V113-04 CobBig launch: source mRotation=+PI/2 renders as Godot -PI/2 (tip up); Z=0, unteleported",
            MathF.Abs(cob.Rotation - MathF.PI / 2f) < 1e-5f &&
            MathF.Abs(cob.DrawRotationRadians + MathF.PI / 2f) < 1e-5f && cob.Z == 0f && !cob.Teleported);
        for (var i = 1; i <= 89; i++) cob.AdvanceCobMotion();
        Check("v1.1.3 V113-04 CobBig teleport at Z<-700: row/X = target (500+0.001), source mRotation=-PI/2 -> Godot +PI/2 (tip down), velZ=+8",
            cob.Teleported && cob.Row == 3 && MathF.Abs(cob.X - 500.001f) < 0.01f &&
            MathF.Abs(cob.Rotation + MathF.PI / 2f) < 1e-5f &&
            MathF.Abs(cob.DrawRotationRadians - MathF.PI / 2f) < 1e-5f &&
            MathF.Abs(cob.VelocityZ - 8f) < 1e-6f);
        var landingDraw = cob.DrawRotationRadians;
        for (var i = 0; i < 5; i++) cob.AdvanceCobMotion();
        Check("v1.1.3 V113-04 CobBig keeps the landing orientation while falling toward Z>-40 (no per-tick spin; rotationSpeed 0)",
            MathF.Abs(cob.DrawRotationRadians - landingDraw) < 1e-6f &&
            MathF.Abs(cob.Rotation + MathF.PI / 2f) < 1e-6f && cob.Z < 0f);
        Check("v1.1.3 V113-05 reticle top-left = mouse+(-36,-28) = CursorObject::Update(-25,-35) + DrawImageCel(IMAGE_COBCANNON_TARGET,-11,+7,0)",
            CobCannonRules.CursorBaseOffsetX == -25 && CobCannonRules.CursorBaseOffsetY == -35 &&
            CobCannonRules.TargetCelOffsetX == -11 && CobCannonRules.TargetCelOffsetY == 7 &&
            CobCannonRules.TargetTopLeftOffsetX == -36 && CobCannonRules.TargetTopLeftOffsetY == -28 &&
            CobCannonRules.CursorBaseOffsetX + CobCannonRules.TargetCelOffsetX == CobCannonRules.TargetTopLeftOffsetX &&
            CobCannonRules.CursorBaseOffsetY + CobCannonRules.TargetCelOffsetY == CobCannonRules.TargetTopLeftOffsetY);
    }
}

