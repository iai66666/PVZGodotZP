using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

public partial class LevelScene
{
    /// <summary>v1.0.29 Extra Balance Adjustments regression assertions: Cactus piercing and
    /// Cattail homing retarget rules + the persisted master switch. Pure rule checks only; the
    /// live projectile update loop is covered separately by the headless/true-1x probe.</summary>
    private void RunExtraBalanceSelfTests()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var spikeDef = catalog.GetProjectile("SPIKE");
        var homingDef = catalog.GetProjectile("CATTAIL_SPIKE");
        var wasEnabled = ExtraBalanceOptions.Enabled;
        var wasMenu = MenuSettings.ExtraBalanceAdjustments;
        try
        {
            ExtraBalanceOptions.Enabled = true;
            MenuSettings.ExtraBalanceAdjustments = true;
            var spike = new SpikeProjectile(0x7B01, spikeDef, 0f, 0f, 2, 3.33f, 20, 0f, false,
                DamageRangeFlags.Ground);
            var homing = new HomingSpikeProjectile(0x7B02, homingDef, 0f, 0f, 2, 2f, 20, 0f, false,
                DamageRangeFlags.Ground | DamageRangeFlags.Flying | DamageRangeFlags.Dog, 0x1234, TerrainKind.Day, 5);
            var spikeOff = new SpikeProjectile(0x7B03, spikeDef, 0f, 0f, 2, 3.33f, 20, 0f, false,
                DamageRangeFlags.Ground);

            Check("v1.0.29 extra-balance derived switches follow master Enabled",
                ExtraBalanceOptions.CactusPiercing && ExtraBalanceOptions.CattailHomingRetarget &&
                ExtraBalanceOptions.ThreepeaterEdgeLaneCompensation);
            Check("v1.0.29 Cactus piercing applies only to straight SpikeProjectile, never HomingSpike or other shot types",
                CactusPiercingRules.IsActive(spike) && !CactusPiercingRules.IsActive(homing) &&
                CactusPiercingRules.IsActive(spike) && spike is not HomingSpikeProjectile);
            Check("v1.0.29 Cactus piercing collision flags add Ground|Flying and preserve Dying/other bits",
                CactusPiercingRules.HitFlags(spike) ==
                    (DamageRangeFlags.Ground | DamageRangeFlags.Flying) &&
                CactusPiercingRules.EffectiveHitFlags(DamageRangeFlags.Ground | DamageRangeFlags.Dying) ==
                    (DamageRangeFlags.Ground | DamageRangeFlags.Flying | DamageRangeFlags.Dying) &&
                CactusPiercingRules.HitFlags(homing) ==
                    (DamageRangeFlags.Ground | DamageRangeFlags.Flying | DamageRangeFlags.Dog));

            var ground = new ActorSnapshot(11, "Z_01", true, false, 100f, 250f, 2, 270, true);
            var balloon = new ActorSnapshot(12, "Z_17", true, false, 120f, 250f, 2, 20, true,
                Flying: true, Altitude: 80f);
            var groundFlags = DamageRangeFlags.Ground;
            var widened = CactusPiercingRules.EffectiveHitFlags(groundFlags);
            Check("v1.0.29 balloon/ground EffectedByDamage: original Ground-only rejects balloon, piercing mask reaches both",
                ground.EffectedByDamage(groundFlags) && !balloon.EffectedByDamage(groundFlags) &&
                ground.EffectedByDamage(widened) && balloon.EffectedByDamage(widened) &&
                ground.EffectedByDamage(DamageRangeFlags.Flying) == false);

            Check("v1.0.29 Spike piercing registry deduplicates handles and stops at third distinct target",
                spike.RecordPiercingHit(11) && !spike.RecordPiercingHit(11) && spike.PiercingHitCount == 1 &&
                spike.HasPiercingHit(11) && !CactusPiercingRules.IsThirdHit(spike.PiercingHitCount) &&
                spike.RecordPiercingHit(12) && !CactusPiercingRules.IsThirdHit(spike.PiercingHitCount) &&
                spike.RecordPiercingHit(13) && spike.PiercingHitCount == 3 &&
                CactusPiercingRules.IsThirdHit(spike.PiercingHitCount) &&
                homing.PiercingHitCount == 0);

            // Cattail target selection: all rows, EffectedByDamage(11), flying +10000, nearest to
            // plant anchor (X+40,Y+40), strict > keeps the first board-order actor on ties.
            var anchorX = 320f; var anchorY = 290f;
            var nearGround = new ActorSnapshot(21, "Z_01", true, false, 240f, 250f, 2, 270, true);
            var farGround = new ActorSnapshot(22, "Z_01", true, false, 600f, 250f, 0, 270, true);
            var farBalloon = new ActorSnapshot(23, "Z_17", true, false, 500f, 250f, 4, 20, true,
                Flying: true, Altitude: 90f);
            var dead = new ActorSnapshot(24, "Z_01", true, false, 321f, 290f, 2, 0, false);
            var plant = new ActorSnapshot(25, "P_44", false, true, 321f, 290f, 2, 300, true);
            var hidden = new ActorSnapshot(26, "Z_01", true, false, 322f, 290f, 2, 270, true,
                MindControlled: true, Phase: ActorPhase.Idle);
            var pool = new List<ActorSnapshot> { dead, plant, farGround, hidden, farBalloon, nearGround };
            var pick = CattailTargetingRules.Select(pool, anchorX, anchorY, DamageRangeFlags.Ground |
                DamageRangeFlags.Flying | DamageRangeFlags.Submerged | DamageRangeFlags.Dog);
            Check("v1.0.29 Cattail fresh/retarget rule keeps all-row + flying +10000 priority, skips dead/plant/mind-controlled",
                pick is { Handle: 23 } && pick.Value.Flying);

            var groundOnly = CattailTargetingRules.Select(pool, anchorX, anchorY, DamageRangeFlags.Ground);
            Check("v1.0.29 Cattail rule with Ground flags picks the nearest living ground actor, not plant/dead/balloon",
                groundOnly is { Handle: 21 });
            var tieA = new ActorSnapshot(31, "Z_01", true, false, 200f, 250f, 2, 270, true);
            var tieB = new ActorSnapshot(32, "Z_01", true, false, 326f, 250f, 2, 270, true);
            var tied = CattailTargetingRules.Select(new[] { tieA, tieB }, anchorX, anchorY, DamageRangeFlags.Ground);
            Check("v1.0.29 Cattail strict-> tie keeps first board-order actor",
                tied is { Handle: 31 });
            var center = CattailTargetingRules.TargetCenter(farBalloon);
            Check("v1.0.29 Cattail target centre = zombieRect centre using live altitude/body top",
                MathF.Abs(center.X - (500f + 36f + 42f / 2f)) < 1e-4f &&
                MathF.Abs(center.Y - (250f - 90f + 0f + 57.5f)) < 1e-4f);

            // In-flight handle is now writable through Retarget; ClearTarget keeps velocity/age.
            homing.SetTargetCenter(111f, 222f);
            var validBefore = homing.HasTarget && homing.TargetHandle == 0x1234 &&
                              MathF.Abs(homing.TargetCenterX - 111f) < 1e-5f;
            homing.Retarget(0x5678, 333f, 444f);
            var retargeted = homing.TargetHandle == 0x5678 && homing.HasTarget &&
                             MathF.Abs(homing.TargetCenterX - 333f) < 1e-5f &&
                             MathF.Abs(homing.TargetCenterY - 444f) < 1e-5f;
            homing.ClearTarget();
            Check("v1.0.29 HomingSpike Retarget replaces handle/centre and ClearTarget only clears HasTarget",
                validBefore && retargeted && !homing.HasTarget && homing.TargetHandle == 0x5678);

            ExtraBalanceOptions.Enabled = false;
            Check("v1.0.29 OFF restores original: no Cactus piercing, Homing excluded, flags unchanged",
                !ExtraBalanceOptions.CactusPiercing && !ExtraBalanceOptions.CattailHomingRetarget &&
                !ExtraBalanceOptions.ThreepeaterEdgeLaneCompensation &&
                !CactusPiercingRules.IsActive(spikeOff) &&
                CactusPiercingRules.HitFlags(spikeOff) == DamageRangeFlags.Ground &&
                !spikeOff.HasPiercingHit(11));

            // Persist the option through the real MenuSettings facade/config key and restore the
            // user's value afterwards (the same pattern as the existing Options selftest).
            MenuSettings.ExtraBalanceAdjustments = false;
            PersistMenuSettings();
            var cfgOff = new ConfigFile();
            var errOff = cfgOff.Load("user://menu_settings.cfg");
            var persistedOff = errOff == Error.Ok &&
                !cfgOff.GetValue("gameplay", "extra_balance_adjustments", true).AsBool() &&
                !ExtraBalanceOptions.Enabled && !ExtraBalanceOptions.CactusPiercing;
            MenuSettings.ExtraBalanceAdjustments = true;
            PersistMenuSettings();
            var cfgOn = new ConfigFile();
            var errOn = cfgOn.Load("user://menu_settings.cfg");
            var persistedOn = errOn == Error.Ok &&
                cfgOn.GetValue("gameplay", "extra_balance_adjustments", false).AsBool() &&
                ExtraBalanceOptions.Enabled && ExtraBalanceOptions.CactusPiercing &&
                ExtraBalanceOptions.CattailHomingRetarget;
            Check("v1.0.29 extra_balance_adjustments persists gameplay/extra_balance_adjustments OFF and ON through MenuSettings",
                persistedOff && persistedOn);
        }
        finally
        {
            ExtraBalanceOptions.Enabled = wasEnabled;
            MenuSettings.ExtraBalanceAdjustments = wasMenu;
            PersistMenuSettings();
        }
    }
}
