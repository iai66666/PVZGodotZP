using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Dev;

public partial class R116World3R119Probe
{
    private async Task RunBlockingAsync()
    {
        // ================= Z_05 pole vaulter vs TALL_NUT (land, col4,row0) =================
        var (scene, rt) = await NewBattleAsync("r119_39_vault", "3-9", 29, Pool39, Picks39);
        var tallSlot = Slot(rt, "TALL_NUT");
        rt.BattleCards[tallSlot].CooldownTicks = 0;
        var planted = rt.TryPlant(tallSlot, 4, 0);
        var (hTall, tall) = PlantAt(rt, 4, 0);
        FinishMower(rt, 0);
        var (hZ, z) = SpawnAt(scene, rt, "Z_05", 470f, 0);
        Check("pole-vault block setup: TALL_NUT at col4,row0 (x=360, HP8000), Z_05 spawned to its right",
            planted && hTall != 0 && tall != null && tall.Health == 8000 && z != null && z.Definition.LegacyId == "POLE_VAULTING_ZOMBIE",
            "tall=" + tall?.Health + " z=" + z?.Definition.LegacyId + " x=" + F(z?.X ?? -1));
        var g = 0; while (z != null && z.Phase != ActorPhase.Vaulting && g++ < 700) rt.Step();
        Check("Z_05 reaches TALL_NUT and enters Vaulting from PRE_VAULT (not yet Vaulted; anim_jump started)",
            z != null && z.Phase == ActorPhase.Vaulting && !z.Vaulted && z.VaultElapsedTicks == 0 && z.VaultDurationTicks == 180,
            "guard=" + g + " phase=" + z?.Phase + " x=" + F(z?.X ?? -1) + " dur=" + z?.VaultDurationTicks);
        var xBeforeBlock = z!.X;
        g = 0; while (z.Phase == ActorPhase.Vaulting && g++ < 400) rt.Step();
        Check("Z_05 vault is BLOCKED by TALL_NUT in the 0.6..0.7 window: Vaulted=true, Walking, X=plant.X (360), Altitude=30, Falling",
            z.Phase != ActorPhase.Vaulting && z.Vaulted && z.Phase == ActorPhase.Walking && Math.Abs(z.X - tall!.X) < 0.01f && Math.Abs(z.X - 360f) < 0.01f &&
            Math.Abs(z.Altitude - 30f) < 0.001f && z.Falling && g >= 100 && g <= 140 && tall.Health == 8000,
            "ticks=" + g + " x=" + F(xBeforeBlock) + "->" + F(z.X) + " plantX=" + F(tall?.X ?? -1) + " alt=" + F(z.Altitude) + " falling=" + z.Falling + " vaulted=" + z.Vaulted);
        Check("after aJumpEnds the pole-vaulter attack rect is the ordinary melee rect (50,20,115)",
            Math.Abs(ZombieAttackRules.GetAttackRect(z).Left - 50f) < 0.01f && Math.Abs(ZombieAttackRules.GetAttackRect(z).Width - 20f) < 0.01f);
        await Frames(3);
        var znode = ActorNode(scene, hZ);
        Check("blocked polevaulter sprite is lifted by altitude 30: Z_05 visual root (9,-19) -> Sprite.Position.Y=-49; body still visible",
            znode?.Sprite != null && Math.Abs(znode.Sprite.Position.X - 9f) < 0.05f && Math.Abs(znode.Sprite.Position.Y - (-19f - z.Altitude)) < 0.05f && znode.Sprite.Body?.LastDrawnPartCount >= 1,
            "spritePos=" + znode?.Sprite?.Position + " alt=" + F(z.Altitude) + " anim=" + znode?.Sprite?.Body?.CurrentAnimation?.Name + " parts=" + znode?.Sprite?.Body?.LastDrawnPartCount);
        await Shot("tallnut_blocks_polevault_bonk");
        var fallTicks = 0; while (z.Falling && fallTicks < 60) { rt.Step(); fallTicks++; }
        Check("HEIGHT_FALLING decrements altitude 1 per tick for 30 ticks to 0 then clears Falling; zombie stays on its side (X > plant.X-40)",
            fallTicks == 30 && !z.Falling && Math.Abs(z.Altitude) < 0.001f && z.X > tall.X - 40f && z.Vaulted,
            "fallTicks=" + fallTicks + " x=" + F(z.X) + " plantX=" + F(tall.X) + " alt=" + F(z.Altitude));
        g = 0; while (z.Phase != ActorPhase.Attacking && g++ < 200) rt.Step();
        Check("blocked pole-vaulter stops at the TallNut and starts Attacking/Eating instead of passing",
            z.Phase == ActorPhase.Attacking && z.X > tall.X - 40f && tall.IsAlive, "guard=" + g + " x=" + F(z.X) + " phase=" + z.Phase);
        var hp0 = tall.Health; for (var i = 0; i < 70; i++) rt.Step(); await Frames(3);
        Check("TallNut is actually chewed by the blocked pole-vaulter: HP 8000 -> " + tall.Health + " (chomp_soft/wallnut_eat_small data path)",
            tall.Health < hp0 && tall.IsAlive && tall.Health == 8000 - (hp0 - tall.Health), "hp=" + tall.Health);
        await Shot("tallnut_blocked_polevault_eating");
        scene.QueueFree(); await Frames(3);

        // ================= Z_15 dolphin rider vs TALL_NUT on TOP of LilyPad (col4,row2) =================
        var (scene2, rt2) = await NewBattleAsync("r119_39_djump", "3-9", 29, Pool39, Picks39);
        var lilySlot = Slot(rt2, "LILY_PAD"); tallSlot = Slot(rt2, "TALL_NUT");
        rt2.BattleCards[lilySlot].CooldownTicks = 0; var lilyOk = rt2.TryPlant(lilySlot, 4, 2);
        rt2.BattleCards[tallSlot].CooldownTicks = 0; var topOk = rt2.TryPlant(tallSlot, 4, 2);
        FinishMower(rt2, 2);
        var (hTall2, tall2) = TopPlantAt(rt2, 4, 2);
        var (hD, d) = SpawnAt(scene2, rt2, "Z_15", 780f, 2);
        Check("dolphin block setup: LilyPad+TALL_NUT top at col4,row2, Z_15 spawned in water row2",
            lilyOk && topOk && hTall2 != 0 && tall2 != null && tall2.Definition.LegacyId == "TALL_NUT" && tall2.Health == 8000 && d != null && d.Definition.LegacyId == "DOLPHIN_RIDER_ZOMBIE",
            "lily=" + lilyOk + " top=" + topOk + " tallH=" + tall2?.Health);
        g = 0; while (d != null && d.DolphinPhase != DolphinRiderPhase.Riding && g++ < 600) rt2.Step();
        g = 0; while (d != null && d.DolphinPhase != DolphinRiderPhase.InJump && g++ < 700) rt2.Step();
        var topTarget = false;
        if (d != null && rt2.Bridge is ActorSceneBridge br && br.TryGetPlantTarget(d, out var vt)) topTarget = vt.ActorId.Value == "P_24" && vt.Handle == hTall2;
        Check("riding Z_15 reaches the cell: jumps toward the TOP plant P_24 TALL_NUT (not LilyPad base), phase DolphinInJump",
            d != null && d.DolphinPhase == DolphinRiderPhase.InJump && d.Phase == ActorPhase.DolphinInJump && topTarget,
            "phase=" + d?.DolphinPhase + "/" + d?.Phase + " targetTop=" + topTarget);
        await Frames(3); await Shot("dolphin_jump_toward_tallnut_before_bonk");
        var cuesSplashBefore = 0; // real runtime cue introspection is not exposed; state/pose checks below cover the skipped .49 branch
        g = 0; while (d!.DolphinPhase == DolphinRiderPhase.InJump && g++ < 300) rt2.Step();
        Check("Z_15 dolphin jump is BLOCKED by TALL_NUT at the 0.30 timed event: WalkingInPool, Falling, Altitude 30, X=plant.X+25 (~385 minus same-tick step), anim_swim, speed .23..37",
            d.DolphinPhase == DolphinRiderPhase.WalkingInPool && d.Phase == ActorPhase.Walking && d.Falling && Math.Abs(d.Altitude - 30f) < 0.001f &&
            d.X >= tall2!.X + 24.6f && d.X <= tall2.X + 25.01f && d.WalkAnimation == "anim_swim" && !d.ComponentOwnsWalk && !d.ChewBlocked && d.InPool &&
            d.Speed >= 0.2299f && d.Speed <= 0.3701f && d.HasAttackRectOverride && d.AttackLeftOverride == 30f && d.AttackWidthOverride == 30f &&
            d.HasBodySpanOverride && d.BodySpanLeftOverride == 20f && d.BodySpanWidthOverride == 42f && g >= 60 && g <= 85 && tall2.Health == 8000,
            "ticks=" + g + " x=" + F(d.X) + " plantX=" + F(tall2?.X ?? -1) + " alt=" + F(d.Altitude) + " phase=" + d.DolphinPhase + "/" + d.Phase + " speed=" + F(d.Speed));
        await Frames(3);
        var dnode = ActorNode(scene2, hD);
        Check("blocked dolphin pose uses WALKING_IN_POOL offsets: anim_swim, DrawPos Y offset +50, Sprite lifted by altitude 30 (no waterline clip while alive/falling)",
            dnode?.Sprite?.Body?.CurrentAnimation?.Name == "anim_swim" && Math.Abs(dnode.Sprite.Position.X - 15f) < 0.05f &&
            Math.Abs(dnode.Sprite.Position.Y - (-8f + 50f - d.Altitude)) < 0.05f && dnode.Sprite.Body?.ClipBottomLocal == null,
            "anim=" + dnode?.Sprite?.Body?.CurrentAnimation?.Name + " pos=" + dnode?.Sprite?.Position + " alt=" + F(d.Altitude) + " clip=" + dnode?.Sprite?.Body?.ClipBottomLocal);
        await Shot("tallnut_blocks_dolphin_jump_bonk");
        var dFall = 0; while (d.Falling && dFall < 60) { rt2.Step(); dFall++; }
        Check("blocked dolphin falls for 30 ticks, Altitude -> 0 / Falling=false; still at the TallNut side (X > plant.X-40), not passed",
            dFall == 30 && !d.Falling && Math.Abs(d.Altitude) < 0.001f && d.X > tall2.X - 40f && d.DolphinPhase == DolphinRiderPhase.WalkingInPool,
            "fallTicks=" + dFall + " x=" + F(d.X) + " plantX=" + F(tall2.X) + " alt=" + F(d.Altitude));
        g = 0; while (d.Phase != ActorPhase.Attacking && g++ < 200) rt2.Step();
        Check("blocked dolphin (WalkingInPool) succeeds from the fall and starts eating the TallNut (no re-jump)",
            d.Phase == ActorPhase.Attacking && d.DolphinPhase == DolphinRiderPhase.WalkingInPool && tall2.IsAlive, "guard=" + g + " x=" + F(d.X) + " phase=" + d.Phase);
        var hpD = tall2.Health; for (var i = 0; i < 70; i++) rt2.Step(); await Frames(3);
        Check("dolphin rider chews the blocking TallNut: HP 8000 -> " + tall2.Health, tall2.Health < hpD && tall2.IsAlive, "hp=" + tall2.Health);
        await Shot("tallnut_blocked_dolphin_eating");
        scene2.QueueFree(); await Frames(3);
    }
}
