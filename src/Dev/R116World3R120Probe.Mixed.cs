using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Dev;

public partial class R116World3R120Probe
{
    private static BattleProjectile SpawnPea(LevelRuntime rt, string id, float x, int row)
    {
        var y = BoardGeometry.GridToPixelY(0, row, rt.Plan.Terrain);
        rt.SpawnProjectile(new ActorProjectileRequest(0, id, x, y, row, 3.33f, 20));
        return rt.Projectiles[^1];
    }

    /// <summary>One real 3-10 Battle scene, 10 chosen cards; every new plant and every new
    /// zombie type is exercised in this SAME runtime/board (nothing teleports to another level).</summary>
    private async Task RunMixedAsync(GameData data, ActorCatalog cat)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r120_310_mix_" + _tag, 30, Pool310));
        var (scene, rt) = await BootAsync("3-10");
        var cg = 0; while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && cg++ < 100000) rt.Step();
        Check("3-10 real chooser: 24 cards equal Pool310, TALL_NUT last, required 6/capacity 10, phase Chooser",
            rt.Phase == LevelPhase.Chooser && rt.ChooserPoolSeedIds.Count == 24 && rt.ChooserPoolSeedIds.SequenceEqual(Pool310) && rt.ChooserPoolSeedIds[^1] == "TALL_NUT" &&
            rt.ChooserRequiredCount == 6 && rt.Definition.SeedBank.Capacity == 10,
            "phase=" + rt.Phase + " n=" + rt.ChooserPoolSeedIds.Count + " last=" + (rt.ChooserPoolSeedIds.Count > 0 ? rt.ChooserPoolSeedIds[^1] : "-"));
        typeof(LevelScene).GetMethod("SettleChooserForTest", Flags)?.Invoke(scene, null);
        await Frames(4);
        await Shot("chooser_24_310");
        await ConfirmChooserAndBattle(scene, rt, PicksMixed);
        FreezeWaves(rt);
        SetFld(rt, "_battleSun", 999999);
        foreach (var r in Enumerable.Range(0, 6)) FinishMower(rt, r);
        var slots = PicksMixed.ToDictionary(id => id, id => Slot(rt, id));
        Check("3-10 chooser accepts 10 picked cards (capacity 10; required 6) -> real Battle WaveCount 30 with all 7 new plants present",
            rt.Phase == LevelPhase.Battle && rt.BattleCards.Count == 10 && rt.WaveCount == 30 && rt.Seed == _seed &&
            slots.Values.All(s => s >= 0) && PicksMixed.All(id => rt.BattleCards.Any(c => c.SeedId == id)),
            Describe(rt) + " cards=" + rt.BattleCards.Count + " [" + string.Join(",", rt.BattleCards.Select(c => c.SeedId)) + "]");
        await Shot("mixed_battle_10card_start");
        bool Plant(string seed, int col, int row) { rt.BattleCards[slots[seed]].CooldownTicks = 0; return rt.TryPlant(slots[seed], col, row); }

        // ============================================================ TORCHWOOD: PEA -> FIRE_PEA, 40 + 13 splash
        var torchOK = Plant("TORCHWOOD", 3, 0);
        var (hTorch, torch) = PlantAt(rt, 3, 0);
        Check("MIXED plant TORCHWOOD at land col3,row0 (same 3-10 battle, sun 999999)",
            torchOK && hTorch != 0 && torch != null && torch.Definition.LegacyId == "TORCHWOOD" && torch.Health == 300, "ok=" + torchOK + " h=" + hTorch);
        var pea0 = SpawnPea(rt, "PEA", 300f, 0);
        var (hFa, zFireA) = SpawnAt(scene, rt, "Z_01", 460f, 0);
        var (hFb, zFireB) = SpawnAt(scene, rt, "Z_01", 510f, 0);
        rt.Step();
        var fire = rt.Projectiles.FirstOrDefault(p => p.Id == pea0.Id);
        Check("MIXED TORCHWOOD converts PEA at x=300 on the next plant tick: FIRE_PEA damage 40, row0, live in this battle",
            fire != null && fire.ProjectileId == "FIRE_PEA" && fire.Damage == 40 && fire.Row == 0 && fire.IsFireball,
            fire == null ? "missing" : "id=" + fire.ProjectileId + " dmg=" + fire.Damage + " x=" + F(fire.X));
        await Frames(3); await Shot("mixed_torchwood_fire_pea");
        var fg = 0; while (fg++ < 220 && (zFireA == null || zFireA.Health == 270)) rt.Step();
        Check("MIXED FIRE_PEA hit: Z_01 A 270->230 (40 direct), B 270->257 (13 splash) in the 3-10 mixed battle",
            zFireA != null && zFireB != null && zFireA.Health == 230 && zFireB.Health == 257, "guard=" + fg + " A=" + zFireA?.Health + " B=" + zFireB?.Health);
        await Frames(3); await Shot("mixed_torchwood_fire_hits");
        KillAliveZombies(rt); for (var i = 0; i < 3; i++) rt.Step();

        // ============================================================ THREEPEATER: 3-lane volley
        var threeOK = Plant("THREEPEATER", 1, 1);
        var (hThree, three) = PlantAt(rt, 1, 1);
        Check("MIXED plant THREEPEATER at land col1,row1", threeOK && hThree != 0 && three != null && three.Definition.LegacyId == "THREEPEATER" && three.Health == 300, "ok=" + threeOK + " h=" + hThree);
        var zRows = new Dictionary<int, long>();
        foreach (var rr in new[] { 0, 1, 2 })
        {
            var (hh, zst) = SpawnAt(scene, rt, "Z_01", 650f, rr);
            zRows[rr] = hh;
            if (zst != null) { zst.AiEnabled = false; zst.Speed = 0f; }
        }
        Check("MIXED three targets Z_01 frozen at x=650 on rows 0,1,2", zRows.Count == 3 && zRows.Values.All(h => h != 0), string.Join(",", zRows.Select(kv => kv.Key + "=" + kv.Value)));
        three!.AttackCooldown = 1;
        var beforeIds = rt.Projectiles.Select(p => p.Id).ToHashSet();
        var tw = 0; while (tw++ < 400 && rt.Projectiles.All(p => beforeIds.Contains(p.Id))) rt.Step();
        var volley = rt.Projectiles.Where(p => !beforeIds.Contains(p.Id)).ToList();
        Check("MIXED THREEPEATER attack cycle fires exactly 3 peas to rows 2,1,0 (row+1, row, row-1) from one card",
            volley.Count == 3 && volley[0].Row == 2 && volley[1].Row == 1 && volley[2].Row == 0,
            "count=" + volley.Count + " rows=[" + string.Join(",", volley.Select(p => p.Row)) + "] steps=" + tw);
        await Frames(3); await Shot("mixed_threepeater_volley");
        var hg = 0; while (hg++ < 300 && zRows.Values.Any(h => Snap(rt).Any(s => s.Handle == h && s.IsAlive && s.Health >= 270))) rt.Step();
        var afterThree = Snap(rt);
        Check("MIXED three rows all take the ordinary 20 pea damage (270->250); row0 THREEPEATER pea is NOT converted by Torchwood",
            zRows.Values.All(h => afterThree.Any(s => s.Handle == h && s.IsAlive && s.Health == 250)),
            string.Join(",", zRows.Values.Select(h => h + ":hp" + afterThree.FirstOrDefault(s => s.Handle == h).Health)) + " guard=" + hg);
        KillAliveZombies(rt); for (var i = 0; i < 3; i++) rt.Step();
        var combat = (IActorCombatBridge)rt.Bridge;
        combat.ApplyDamageToActor((int)hThree, 99999, DamageKind.Normal); rt.Step();

        // ============================================================ TANGLE_KELP: water grab/drag (100 ticks)
        var kelpOK = Plant("TANGLE_KELP", 2, 2);
        var (hKelp, kelp) = PlantAt(rt, 2, 2);
        Check("MIXED plant TANGLE_KELP on the empty water cell col2,row2 (cost 25 through the real card)",
            kelpOK && hKelp != 0 && kelp != null && kelp.Definition.LegacyId == "TANGLE_KELP" && kelp.Health == 300 && kelp.Definition.Placement?.RequiresWater == true, "ok=" + kelpOK + " h=" + hKelp);
        var (hKz, kelpZ) = SpawnAt(scene, rt, "Z_01", 240f, 2);
        var kg = 0; while (kg++ < 80 && kelp != null && kelp.State != TangleKelpComponent.StateGrabbing) rt.Step();
        Check("MIXED TANGLE_KELP locks the same-row in-pool Z_01: StateGrabbing, TargetHandle = victim",
            kelp != null && kelp.State == TangleKelpComponent.StateGrabbing && kelp.TargetHandle == hKz, "state=" + kelp?.State + " target=" + kelp?.TargetHandle + " z=" + hKz + " guard=" + kg);
        await Frames(3); await Shot("mixed_tanglekelp_grab");
        var kd = 0; while (kd++ < 160 && Snap(rt).Any(s => s.Handle == hKelp && s.IsAlive)) rt.Step();
        Check("MIXED TANGLE_KELP drags the victim under and both disappear (kelp Die + target DieWithLoot) within its 100-tick grab",
            !Snap(rt).Any(s => s.Handle == hKelp && s.IsAlive) && !Snap(rt).Any(s => s.Handle == hKz && s.IsAlive), "steps=" + kd);
        for (var i = 0; i < 3; i++) rt.Step();

        // ============================================================ TALL_NUT on LILY_PAD: Z_15 dolphin jump blocked
        var lilyOK = Plant("LILY_PAD", 4, 2);
        var topOK = Plant("TALL_NUT", 4, 2);
        var (hTall2, tall2) = TopPlantAt(rt, 4, 2);
        Check("MIXED LILY_PAD + TALL_NUT top stacked at water col4,row2 (x=360, HP8000) in the same battle",
            lilyOK && topOK && hTall2 != 0 && tall2 != null && tall2.Definition.LegacyId == "TALL_NUT" && tall2.Health == 8000 &&
            Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && Math.Abs(s.X - 360f) < 0.5f) == 2,
            "lily=" + lilyOK + " top=" + topOK + " hp=" + tall2?.Health);
        var (hD, d) = SpawnAt(scene, rt, "Z_15", 780f, 2);
        var dg = 0; while (dg++ < 700 && d != null && d.DolphinPhase != DolphinRiderPhase.Riding) rt.Step();
        dg = 0; while (dg++ < 700 && d != null && d.DolphinPhase != DolphinRiderPhase.InJump) rt.Step();
        Check("MIXED Z_15 DOLPHIN_RIDER reaches the water-row LilyPad+TallNut top and jumps toward the top plant (DolphinInJump)",
            d != null && d.DolphinPhase == DolphinRiderPhase.InJump && d.Phase == ActorPhase.DolphinInJump, "dolphin=" + d?.DolphinPhase + "/" + d?.Phase);
        await Frames(2); await Shot("mixed_dolphin_jump_toward_tallnut");
        dg = 0; while (dg++ < 300 && d != null && d.DolphinPhase == DolphinRiderPhase.InJump) rt.Step();
        Check("MIXED Z_15 dolphin jump is BLOCKED by TALL_NUT at 0.30: WalkingInPool, Falling, Altitude 30, X=plant.X+25, still HP8000; anim_swim",
            d != null && d.DolphinPhase == DolphinRiderPhase.WalkingInPool && d.Falling && Math.Abs(d.Altitude - 30f) < 0.001f &&
            d.X >= tall2!.X + 24.6f && d.X <= tall2.X + 25.01f && d.WalkAnimation == "anim_swim" && tall2.Health == 8000 && dg >= 60 && dg <= 85,
            "ticks=" + dg + " x=" + F(d?.X ?? -1) + " plantX=" + F(tall2?.X ?? -1) + " alt=" + F(d?.Altitude ?? -1) + " falling=" + d?.Falling);
        await Frames(3); await Shot("mixed_tallnut_blocks_dolphin");
        var df = 0; while (d != null && d.Falling && df++ < 60) rt.Step();
        Check("MIXED blocked dolphin falls exactly 30 ticks (Altitude 30->0, Falling=false) at the TallNut",
            df == 30 && d != null && !d.Falling && Math.Abs(d.Altitude) < 0.001f && d.X > tall2.X - 40f, "fallTicks=" + df + " x=" + F(d?.X ?? -1));
        dg = 0; while (d != null && d.Phase != ActorPhase.Attacking && dg++ < 200) rt.Step();
        var hpTall2 = tall2.Health; for (var i = 0; i < 70; i++) rt.Step();
        Check("MIXED blocked dolphin starts Attacking and chews the TallNut (HP 8000 -> " + tall2.Health + "), LilyPad base survives",
            d != null && d.Phase == ActorPhase.Attacking && tall2.Health < hpTall2 && Snap(rt).Any(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 360 && s.IsBasePlant));
        await Frames(3); await Shot("mixed_tallnut_blocked_dolphin_eating");
        KillAliveZombies(rt); for (var i = 0; i < 3; i++) rt.Step();

        // ============================================================ TALL_NUT on land: Z_05 pole vault blocked
        var tall5OK = Plant("TALL_NUT", 4, 5);
        var (hTall5, tall5) = PlantAt(rt, 4, 5);
        Check("MIXED second TALL_NUT planted on land col4,row5 (x=360, HP8000) from the same card slot", tall5OK && hTall5 != 0 && tall5 != null && tall5.Health == 8000 && tall5.Definition.LegacyId == "TALL_NUT");
        var (hP, zP) = SpawnAt(scene, rt, "Z_05", 470f, 5);
        var pg = 0; while (pg++ < 800 && zP != null && zP.Phase != ActorPhase.Vaulting) rt.Step();
        Check("MIXED Z_05 POLE_VAULTING reaches TALL_NUT and starts its 180-tick vault",
            zP != null && zP.Phase == ActorPhase.Vaulting && !zP.Vaulted && zP.VaultDurationTicks == 180, "guard=" + pg + " phase=" + zP?.Phase + " x=" + F(zP?.X ?? -1));
        pg = 0; while (pg++ < 300 && zP != null && zP.Phase == ActorPhase.Vaulting) rt.Step();
        Check("MIXED Z_05 pole vault BLOCKED by TALL_NUT in 0.60..0.70: Vaulted, Walking, X=plant.X=360, Altitude 30, Falling, HP still 8000",
            zP != null && zP.Vaulted && zP.Phase == ActorPhase.Walking && Math.Abs(zP.X - 360f) < 0.01f && Math.Abs(zP.Altitude - 30f) < 0.001f && zP.Falling && tall5!.Health == 8000 && pg >= 100 && pg <= 140,
            "ticks=" + pg + " x=" + F(zP?.X ?? -1) + " alt=" + F(zP?.Altitude ?? -1) + " falling=" + zP?.Falling);
        await Frames(3); await Shot("mixed_tallnut_blocks_polevault");
        var pf = 0; while (zP != null && zP.Falling && pf++ < 60) rt.Step();
        pg = 0; while (zP != null && zP.Phase != ActorPhase.Attacking && pg++ < 200) rt.Step();
        var hpTall5 = tall5!.Health; for (var i = 0; i < 70; i++) rt.Step();
        Check("MIXED blocked pole vaulter falls 30 ticks, then Attacking and eats TALL_NUT (HP " + hpTall5 + " -> " + tall5.Health + ")",
            pf == 30 && zP != null && zP.Phase == ActorPhase.Attacking && tall5.Health < hpTall5 && tall5.IsAlive, "fall=" + pf + " hp=" + tall5.Health);
        await Frames(3); await Shot("mixed_tallnut_blocked_polevault_eating");
        KillAliveZombies(rt); for (var i = 0; i < 3; i++) rt.Step();

        // ============================================================ SQUASH: one-shot on row4
        var spikeOK = Plant("SPIKEWEED", 3, 4);
        var (hSpike, spike) = PlantAt(rt, 3, 4);
        Check("MIXED plant SPIKEWEED on land col3,row4 from its card", spikeOK && hSpike != 0 && spike != null && spike.Definition.LegacyId == "SPIKEWEED" && spike.Health == 300, "ok=" + spikeOK + " h=" + hSpike);
        var sqOK = Plant("SQUASH", 4, 4);
        var (hSq, sq) = PlantAt(rt, 4, 4);
        Check("MIXED plant SQUASH on land col4,row4 (same battle) idle StateNotReady", sqOK && hSq != 0 && sq != null && sq.State == SquashComponent.StateNotReady && sq.TargetHandle == 0, "state=" + sq?.State);
        var (hSz, sqZ) = SpawnAt(scene, rt, "Z_01", 425f, 4);
        var sawLook = false; var sawRising = false; var sawFalling = false; var sqShot = false; var sqSteps = 0;
        while (sqSteps++ < 500 && sq != null && Snap(rt).Any(s => s.Handle == hSq && s.IsAlive))
        {
            rt.Step();
            if (sq == null) break;
            if (sq.State == SquashComponent.StateLook) sawLook = true;
            if (sq.State == SquashComponent.StateRising) sawRising = true;
            if (sq.State == SquashComponent.StateFalling) sawFalling = true;
            if (!sqShot && sq.SquashDamageApplied)
            {
                sqShot = true;
                await Frames(3); await Shot("mixed_squash_impact");
            }
        }
        Check("MIXED SQUASH one-shot: Look -> Rising -> Falling with StateTimer machine, one damage event kills Z_01 (270hp), Squash disappears; Spikeweed untouched",
            sawLook && sawRising && sawFalling && sq != null && sq.SquashHitCount == 1 && sq.SquashDamageApplied && !sq.IsAlive &&
            !Snap(rt).Any(s => s.Handle == hSz && s.IsAlive) && Snap(rt).Any(s => s.Handle == hSpike && s.IsAlive),
            "look=" + sawLook + " rising=" + sawRising + " falling=" + sawFalling + " hits=" + sq?.SquashHitCount + " alive=" + sq?.IsAlive + " steps=" + sqSteps);
        await Frames(3); await Shot("mixed_squash_gone");

        // ============================================================ SPIKEWEED: ground damage as Z_01 walks over it
        var (hSz2, spikeZ) = SpawnAt(scene, rt, "Z_01", 270f, 4);
        var sg = 0; while (sg++ < 400 && spikeZ != null && spikeZ.Health == 270) rt.Step();
        Check("MIXED SPIKEWEED deals its 20 damage to a walking Z_01 on row4 (HP 270 -> " + (spikeZ?.Health ?? -1) + "), spike stays 300 alive",
            spikeZ != null && spikeZ.Health < 270 && spikeZ.Health >= 230 && spike != null && spike.IsAlive && spike.Health == 300, "guard=" + sg + " hp=" + spikeZ?.Health);
        await Frames(3); await Shot("mixed_spikeweed_damage");
        KillAliveZombies(rt); for (var i = 0; i < 3; i++) rt.Step();

        // ============================================================ JALAPENO: row-wide burn at T+100
        var jalOK = Plant("JALAPENO", 5, 4);
        var (hJal, jal) = PlantAt(rt, 5, 4);
        Check("MIXED plant JALAPENO at land col5,row4: fuse StateTimer 100, same row as Spikeweed", jalOK && hJal != 0 && jal != null && jal.StateTimer == 100, "ok=" + jalOK + " timer=" + jal?.StateTimer);
        var (hJa, zJ1) = SpawnAt(scene, rt, "Z_01", 560f, 4);
        var (hJb, zJ2) = SpawnAt(scene, rt, "Z_02", 640f, 4);
        var (hJn, zJn) = SpawnAt(scene, rt, "Z_01", 600f, 5);
        var jg = 0; while (jg++ < 140 && Snap(rt).Any(s => s.Handle == hJal && s.IsAlive)) rt.Step();
        Check("MIXED JALAPENO detonates after its 100-tick fuse: row4 Z_01 + Z_02 both dead (row-wide burn), same-row Spikeweed survives, neighbour row5 Z_01 untouched",
            jg >= 99 && jg <= 110 && !Snap(rt).Any(s => s.Handle == hJal && s.IsAlive) && !Snap(rt).Any(s => s.Handle == hJa && s.IsAlive) && !Snap(rt).Any(s => s.Handle == hJb && s.IsAlive) &&
            Snap(rt).Any(s => s.Handle == hSpike && s.IsAlive) && Snap(rt).Any(s => s.Handle == hJn && s.IsAlive && s.Health == 270),
            "steps=" + jg + " jalAlive=" + Snap(rt).Any(s => s.Handle == hJal && s.IsAlive) + " row4Targets=" + Snap(rt).Count(s => s.IsZombie && s.IsAlive && s.Row == 4) + " neighbour=" + zJn?.Health);
        await Frames(3); await Shot("mixed_jalapeno_burn");
        KillAliveZombies(rt); for (var i = 0; i < 3; i++) rt.Step();

        // ============================================================ Z_12 SNORKEL: dive in pool row3
        var (hSn, sn) = SpawnAt(scene, rt, "Z_12", 760f, 3);
        var sng = 0; while (sng++ < 1000 && sn != null && !(sn.SnorkelPhase == SnorkelPhase.WalkingInPool && sn.Phase == ActorPhase.Submerged)) rt.Step();
        Check("MIXED Z_12 SNORKEL dives in the 3-10 pool row3: IntoPool -> WalkingInPool + InPool + Submerged (no crash)",
            hSn != 0 && sn != null && sn.SnorkelPhase == SnorkelPhase.WalkingInPool && sn.Phase == ActorPhase.Submerged && sn.InPool && sn.IsAlive,
            "guard=" + sng + " phase=" + sn?.SnorkelPhase + "/" + sn?.Phase + " inPool=" + sn?.InPool + " x=" + F(sn?.X ?? -1));
        await Frames(3); await Shot("mixed_snorkel_dive");

        // ============================================================ Z_13 ZAMBONI: drives on land row0 and lays ice
        foreach (var s in Snap(rt).Where(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_12").ToList())
            ((IActorCombatBridge)rt.Bridge).KillActorWithLoot(s.Handle);
        for (var i = 0; i < 2; i++) rt.Step();
        var iceBefore = rt.IceTimer(0);
        var (hZ13, z13) = SpawnAt(scene, rt, "Z_13", 600f, 0);
        Check("MIXED Z_13 ZAMBONI (legacyId ZOMBONI) spawns on land row0 at X=600 (no ice before: " + iceBefore + ")", hZ13 != 0 && z13 != null && z13.Definition.LegacyId == "ZOMBONI" && iceBefore == 0, "h=" + hZ13 + " legacy=" + z13?.Definition.LegacyId);
        var zg = 0; while (zg++ < 240) rt.Step();
        Check("MIXED Z_13 drives left and lays its real ice trail at T+240: X<580, IceTimer(0)>0, IceMinX(0)<700, CanAddBobSled()=true",
            z13 != null && z13.IsAlive && z13.X < 580f && rt.IceTimer(0) > 0 && rt.IceMinX(0) < 700f && rt.CanAddBobSled(),
            "x=" + F(z13?.X ?? -1) + " timer=" + rt.IceTimer(0) + " minX=" + F(rt.IceMinX(0)) + " ice=" + rt.CanAddBobSled());
        await Frames(3); await Shot("mixed_zamboni_ice");

        // ============================================================ Z_14 BOBSLED_TEAM on that ice (same battle/row)
        var bspawn = rt.SpawnZombieAtForTest("Z_14", 760f, 0);
        rt.Step(); rt.Step(); // the 3 followers are summoned by the leader's spawn tick (same as 3-6 probe)
        var teamAfterSpawn = Snap(rt).Where(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_14").OrderBy(s => s.X).ToList();
        var teamStates = teamAfterSpawn.Select(s => StateOf(rt, s.Handle)).Where(s => s != null).Select(s => s!).ToList();
        Check("MIXED Z_14 BOBSLED_TEAM spawns on the Zamboni ice of the same battle: leader + 3 followers = 4 actors, slots 0..3, X spaced by 50 after the spawn ticks",
            bspawn && teamAfterSpawn.Count == 4 && teamStates.Count == 4 && teamStates.Select(s => s.BobsledSlot).OrderBy(x => x).SequenceEqual(new[] { 0, 1, 2, 3 }) &&
            teamAfterSpawn.Zip(teamAfterSpawn.Skip(1), (a, b) => Math.Abs(b.X - a.X - 50f)).All(d => d < 1.5f),
            "count=" + teamAfterSpawn.Count + " xs=[" + string.Join(",", teamAfterSpawn.Select(s => F(s.X))) + "] slots=[" + string.Join(",", teamStates.Select(s => s.BobsledSlot)) + "]");
        var teamX0 = teamAfterSpawn.ToDictionary(s => s.Handle, s => s.X);
        for (var i = 0; i < 20; i++) rt.Step();
        var teamAfter = Snap(rt).Where(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_14").ToList();
        Check("MIXED Z_14 bobsled team slides left on the ice for 20 more ticks: every member moved (speed 0.6), 4 remain alive",
            teamAfter.Count == 4 && teamAfter.All(s => teamX0.TryGetValue(s.Handle, out var x0) && s.X < x0 - 10f),
            "xs=[" + string.Join(",", teamAfter.Select(s => F(s.X))) + "]");
        await Frames(3); await Shot("mixed_bobsled_team");
        await Frames(2); await Shot("mixed_battle_overview");

        // ============================================================ proof all 7 new plants were really planted in this ONE battle
        Check("MIXED same-battle coexistence tally: 7 new plants planted=7 (TORCHWOOD/THREEPEATER/TANGLE_KELP/TALL_NUT x2/SQUASH/SPIKEWEED/JALAPENO) + 4 new zombies Z_12,Z_13,Z_14,Z_15 all exercised",
            torchOK && threeOK && kelpOK && lilyOK && topOK && tall5OK && sqOK && spikeOK && jalOK && hZ13 != 0 && bspawn && hSn != 0 && hD != 0 && hP != 0 && hFa != 0,
            "plants=[TORCHWOOD,THREEPEATER,TANGLE_KELP,LILY_PAD,TALL_NUT,SQUASH,SPIKEWEED,JALAPENO] zombies=[Z_12,Z_13,Z_14,Z_15,Z_01,Z_02,Z_05]");
        KillAliveZombies(rt); for (var i = 0; i < 2; i++) rt.Step();
        scene.QueueFree(); await Frames(3);
    }
}