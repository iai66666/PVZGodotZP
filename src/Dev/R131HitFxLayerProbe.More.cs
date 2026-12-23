using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

public partial class R131HitFxLayerProbe
{
    // ------------------------------------------------------------------ R5: manual Puff / Scaredy spore (PuffSplat bits only)

    private async Task Row5ManualAsync(string projectileId, float targetX, float spawnX, bool puffSplat, string expectedTexture)
    {
        var name = "row5_" + projectileId.ToLowerInvariant() + "_manual";
        L("=== " + name + ": real 3-1; frozen Z_01 at x=" + F(targetX) + " row5; manual " + projectileId + " at x=" + F(spawnX) + " ===");
        var (scene, rt) = await BootBattleAsync("r131_" + name);
        try
        {
            var (zH, zS) = SpawnAt(scene, rt, "Z_01", targetX, 5);
            Freeze(rt, zH);
            if (zS != null) SetProp(zS, "Health", 100000);
            await Frames(2);
            var targetActor = zH != 0 ? ActorNode(scene, zH) : null;
            Check(name + ": frozen row5 Z_01 at x=" + F(targetX) + " at actor z=51", zH != 0 && targetActor != null && targetActor.ZIndex == RowBandZ.ZombieBody(5),
                "h=" + zH + " z=" + targetActor?.ZIndex);
            var proj = RequestProjectile(rt, projectileId, spawnX, 5, 3.33f, 20);
            var expectType = projectileId == "PUFF" ? typeof(PuffProjectile) : typeof(StraightSporeProjectile);
            Check(name + ": manual host request created " + expectType.Name + " (" + projectileId + ", row5, SplatKind=Puff)",
                proj.GetType() == expectType && proj.Row == 5 && proj.SplatKind == ProjectileSplatKind.Puff,
                "type=" + proj.GetType().Name + " row=" + proj.Row + " splat=" + proj.SplatKind);
            var hitBefore = rt.ProjectileHitCount;
            var guard = 0;
            while (rt.ProjectileHitCount == hitBefore && guard++ < 60) rt.Step();
            var hit = rt.LastProjectileHit;
            Check(name + ": " + projectileId + " hit the row5 zombie at tick " + rt.Tick + "; hit record row=5, particles active=1",
                rt.ProjectileHitCount == hitBefore + 1 && hit is { } hr && hr.Row == 5 && hr.ProjectileId == projectileId && rt.ProjectileParticles.ActiveEffects == 1,
                hit is { } h2 ? "id=" + h2.Id + " type=" + h2.ProjectileId + " pX=" + F(h2.ProjectileX) + " zX=" + F(h2.ZombieX) + " splat=(" + F(h2.SplatX) + "," + F(h2.SplatY) + ") row=" + h2.Row : "no hit record");
            for (var k = 0; k < 4; k++) rt.Step();
            var items = rt.ProjectileParticles.RenderItems;
            Check(name + ": after hit+4 ticks RenderItems non-empty, ALL Row=5, texture " + expectedTexture + " only (PuffSplat has bits, no splat flash): " + ItemsSummary(rt),
                items.Count > 0 && items.All(p => p.Row == 5 && p.Texture == expectedTexture),
                ItemsSummary(rt));
            if (targetActor == null) return;
            var st = await RunHitExperimentAsync(name, scene, targetActor, null);
            Check(name + ": PIXEL ORACLE - row5 " + projectileId + " hit particles PAINTED ON TOP of the row5 zombie; no next row (nextOverlap==0)",
                AboveOwnZombie(st) && st.NextOverlap == 0, StatFields(st));
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    // ------------------------------------------------------------------ R5: FIRE_PEA (FireballImpact reanim at row*10+8, no splat particle)

    private async Task Row5FireAsync()
    {
        const string name = "row5_firepea_manual";
        L("=== " + name + ": real 3-1; frozen Z_01 at x=280 row5; manual FIRE_PEA at x=297 row5 ===");
        var (scene, rt) = await BootBattleAsync("r131_" + name);
        try
        {
            var (zH, zS) = SpawnAt(scene, rt, "Z_01", 280f, 5);
            Freeze(rt, zH);
            if (zS != null) SetProp(zS, "Health", 100000);
            await Frames(2);
            var targetActor = zH != 0 ? ActorNode(scene, zH) : null;
            Check(name + ": frozen row5 Z_01 at x=280 at actor z=51", zH != 0 && targetActor != null && targetActor.ZIndex == RowBandZ.ZombieBody(5),
                "h=" + zH + " z=" + targetActor?.ZIndex);
            if (targetActor == null) return;
            var fire = RequestProjectile(rt, "FIRE_PEA", 297f, 5, 3.33f, 40);
            Check(name + ": manual host request created a real FirePeaProjectile at row5 x=297 (SplatKind=None -> no splat particle in source)",
                fire is FirePeaProjectile && fire.Row == 5 && fire.SplatKind == ProjectileSplatKind.None,
                "type=" + fire.GetType().Name + " row=" + fire.Row + " splat=" + fire.SplatKind);
            await Frames(3);
            var firePlayer = scene.FindChildren("FirePeaProjectile_*", "", true, false).OfType<ReanimPlayer>().FirstOrDefault();
            // r134: FIRE_PEA's REANIM_FIRE_PEA ReanimPlayer is now row-banded at row*10+2 (row5 => 52/eff57)
            // instead of the old global z=44. The hit-FX assertions below are unaffected (row5 z52 is above the zombie).
            Check(name + ": FirePea looping reanim exists before the hit in the R14 expanded row5 projectile band ZIndex 550 (eff555; was global z44/eff49 before r134)",
                firePlayer != null && firePlayer.Definition?.Name == "FirePea" && firePlayer.ZIndex == RowBandZ.Projectile(5) && EffectiveZ(firePlayer) == 5 + RowBandZ.Projectile(5),
                firePlayer == null ? "no ReanimPlayer" : "def=" + firePlayer.Definition?.Name + " z=" + firePlayer.ZIndex + "/eff" + EffectiveZ(firePlayer));
            var guard = 0;
            while (rt.FireImpacts.Count == 0 && guard++ < 60) rt.Step();
            Check(name + ": FIRE_PEA hit created exactly one FireImpactEffect; no ProjectileParticles splat item at all (splat pool empty)",
                rt.FireImpacts.Count == 1 && rt.FireImpacts[0].ZIndex == RowBandZ.HighestEffect(5) && rt.ProjectileParticles.ActiveEffects == 0 && rt.ProjectileParticles.RenderItems.Count == 0,
                "fireImpacts=" + rt.FireImpacts.Count + (rt.FireImpacts.Count > 0 ? " z=" + rt.FireImpacts[0].ZIndex + " reanim=" + rt.FireImpacts[0].Reanim + " x=" + F(rt.FireImpacts[0].X) + " y=" + F(rt.FireImpacts[0].Y) : "") +
                " | particlePool active=" + rt.ProjectileParticles.ActiveEffects + " items=" + rt.ProjectileParticles.RenderItems.Count);
            for (var k = 0; k < 2; k++) rt.Step();
            await Frames(2);
            var impacts = scene.FindChildren("FireballImpact_*", "", true, false).OfType<ReanimPlayer>().ToList();
            var impact = impacts.Count == 1 ? impacts[0] : null;
            Check(name + ": real FireballImpact reanim at expanded row5 highest slot85 = 585 relative / 590 effective (> all actors, < preview591, < HUD592); parent EntityRoot",
                impact != null && impact.ZIndex == RowBandZ.HighestEffect(5) && EffectiveZ(impact) == 5 + RowBandZ.HighestEffect(5) && impact.GetParent() == Fld<Node2D>(scene, "_entityRoot") &&
                RowBandZ.HighestEffect(5) > RowBandZ.DancerArm(5) && EffectiveZ(impact) < LevelLayerZ.CursorPreview && EffectiveZ(impact) < LevelLayerZ.Hud,
                impact == null ? "players=" + impacts.Count : "def=" + impact.Definition?.Name + " z=" + impact.ZIndex + "/eff" + EffectiveZ(impact) + " parent=" + impact.GetParent()?.Name);
            if (impact == null) return;
            var both = await CaptureAsync(name + "_c0_both");
            impact.Visible = false;
            await Frames(1);
            var noFx = await CaptureAsync(name + "_c1_noFireImpact");
            targetActor.Visible = false;
            await Frames(1);
            var bg = await CaptureAsync(name + "_c3_bg_noZombie_noFx");
            impact.Visible = true;
            await Frames(1);
            var fxOnly = await CaptureAsync(name + "_c4_fireImpactOnly_noZombie");
            targetActor.Visible = true;
            await Frames(1);
            var st = Classify(both, noFx, noFx, bg, fxOnly, bg);
            AddStat(name + "_fireballimpact_reanim", st);
            Check(name + ": PIXEL ORACLE - row5 FIRE_PEA hit FX (FireballImpact reanim, z=58/eff63) is PAINTED ON TOP of the row5 zombie (already per-row before r131; unchanged)",
                AboveOwnZombie(st) && st.NextOverlap == 0, StatFields(st));
            Check(name + ": row5 FireballImpact eff590 stays at expanded HighestBoardZ, below CursorPreview591 and HUD592",
                EffectiveZ(impact) < LevelLayerZ.CursorPreview && EffectiveZ(impact) < LevelLayerZ.Hud && EffectiveZ(impact) <= LevelLayerZ.HighestBoardZ);
        }
        finally { scene.QueueFree(); await Frames(3); }
    }
}
