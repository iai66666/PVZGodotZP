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
    private async Task RunRegressionsAsync()
    {
        var data = GameDataLoader.LoadEmbedded();
        var reg = new (string Id, int Ordinal, int Pool, string Last, int Waves)[]
        {
            ("3-1", 21, 17, "LILY_PAD", 10),
            ("3-2", 22, 18, "SQUASH", 20),
            ("3-3", 23, 19, "THREEPEATER", 20),
            ("3-4", 24, 20, "TANGLE_KELP", 30),
            ("3-5", 25, 20, "TANGLE_KELP", 20),
            ("3-6", 26, 21, "JALAPENO", 20),
            ("3-7", 27, 22, "SPIKEWEED", 30),
            ("3-8", 28, 23, "TORCHWOOD", 20),
            ("3-9", 29, 24, "TALL_NUT", 30),
        };
        for (var ri = 0; ri < reg.Length; ri++)
        {
            var spec = reg[ri];
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r120_310_reg_" + spec.Ordinal + "_" + _tag, spec.Ordinal, data.GetLevel(spec.Ordinal).Definition.SeedBank.Chooser!.Pool));
            var (rs, rr) = await BootAsync(spec.Id);
            var g = 0; while (rr.Phase != LevelPhase.Chooser && rr.Phase != LevelPhase.Battle && g++ < 100000) rr.Step();
            Check(spec.Id + " still routes: chooser pool " + spec.Pool + " ending " + spec.Last + ", phase Chooser",
                rr.Phase == LevelPhase.Chooser && rr.ChooserPoolSeedIds.Count == spec.Pool && rr.ChooserPoolSeedIds[^1] == spec.Last,
                "phase=" + rr.Phase + " n=" + rr.ChooserPoolSeedIds.Count + " last=" + (rr.ChooserPoolSeedIds.Count > 0 ? rr.ChooserPoolSeedIds[^1] : "-"));
            string[] picks;
            if (spec.Id == "3-1" || spec.Id == "3-5")
                picks = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "LILY_PAD", "POTATO_MINE" };
            else if (spec.Id == "3-7")
                picks = new[] { "PEASHOOTER", "SUNFLOWER", "WALL_NUT", "LILY_PAD", "JALAPENO", "SPIKEWEED" };
            else if (spec.Id == "3-8")
                picks = new[] { "PEASHOOTER", "SNOW_PEA", "TORCHWOOD", "LILY_PAD", "SUNFLOWER", "JALAPENO" };
            else if (spec.Id == "3-9")
                picks = new[] { "PEASHOOTER", "SUNFLOWER", "TALL_NUT", "LILY_PAD", "SQUASH", "JALAPENO" };
            else picks = rr.ChooserPoolSeedIds.Take(6).ToArray();
            await ConfirmChooserAndBattle(rs, rr, picks);
            Check(spec.Id + " battle reached: WaveCount " + spec.Waves + ", 6 battle cards",
                rr.Phase == LevelPhase.Battle && rr.BattleCards.Count == 6 && rr.WaveCount == spec.Waves,
                "phase=" + rr.Phase + " waves=" + rr.WaveCount + " cards=" + rr.BattleCards.Count);
            if (spec.Id == "3-1" || spec.Id == "3-5")
            {
                FreezeWaves(rr);
                SetFld(rr, "_battleSun", 5000);
                rr.BattleCards[Slot(rr, "LILY_PAD")].CooldownTicks = 0;
                var lily = rr.TryPlant(Slot(rr, "LILY_PAD"), 2, 2);
                rr.BattleCards[Slot(rr, "PEASHOOTER")].CooldownTicks = 0;
                var top = rr.TryPlant(Slot(rr, "PEASHOOTER"), 2, 2);
                Check(spec.Id + " pool regression: LilyPad + top Peashooter on the same water cell still allowed",
                    lily && top && Snap(rr).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && Math.Abs(s.X - 200f) < 0.01f) == 2,
                    "lily=" + lily + " top=" + top);
            }
            if (spec.Id == "3-7")
            {
                FreezeWaves(rr);
                SetFld(rr, "_battleSun", 5000);
                rr.BattleCards[Slot(rr, "SPIKEWEED")].CooldownTicks = 0;
                var spikeOk = rr.TryPlant(Slot(rr, "SPIKEWEED"), 3, 0);
                var (sh, ss) = PlantAt(rr, 3, 0);
                var (zh, zs) = SpawnAt(rs, rr, "Z_01", 270f, 0);
                var sg = 0; while (sg++ < 400 && zs!.Health == 270) rr.Step();
                Check("3-7 Spikeweed regression: still plants on land and deals its 20 damage to a Z_01 walking over it",
                    spikeOk && sh != 0 && ss!.Health == 300 && zs!.Health < 270 && zs.Health >= 230 && ss.IsAlive,
                    "spike=" + spikeOk + " spikeHp=" + ss?.Health + " zombieHp=" + zs?.Health + " guard=" + sg);
            }
            if (spec.Id == "3-4")
            {
                FreezeWaves(rr);
                SetFld(rr, "_battleSun", 5000);
                rr.BattleCards[Slot(rr, "PEASHOOTER")].CooldownTicks = 0;
                var pOk = rr.TryPlant(Slot(rr, "PEASHOOTER"), 4, 0);
                var (ph, pState) = PlantAt(rr, 4, 0);
                FinishMower(rr, 0);
                var (zh5, z5) = SpawnAt(rs, rr, "Z_05", 470f, 0);
                var vg = 0; while (z5 != null && z5.Phase != ActorPhase.Vaulting && vg++ < 800) rr.Step();
                var vg2 = 0; while (z5 != null && z5.Phase == ActorPhase.Vaulting && vg2++ < 500) rr.Step();
                Check("3-4 WITHOUT TallNut: Z_05 still vaults over the first ordinary plant (Peashooter) and lands beyond it; pool has no TALL_NUT",
                    pOk && ph != 0 && pState != null && !rr.ChooserPoolSeedIds.Contains("TALL_NUT") && z5 != null && z5.Vaulted && z5.Phase == ActorPhase.Walking &&
                    !z5.Falling && Math.Abs(z5.Altitude) < 0.001f && z5.X >= 280f && z5.X <= 300f && z5.X < pState!.X - 50f && vg2 >= 170 && vg2 <= 190,
                    "vaultTicks=" + vg2 + " x=" + F(z5?.X ?? -1) + " plantX=" + F(pState?.X ?? -1) + " vaulted=" + z5?.Vaulted + " alt=" + F(z5?.Altitude ?? -1));
                await Frames(3); await Shot("reg_34_polevault_over_peashooter_no_tallnut");
                KillAliveZombies(rr);
            }
            if (spec.Id == "3-8")
            {
                FreezeWaves(rr);
                SetFld(rr, "_battleSun", 5000);
                var ls = Slot(rr, "LILY_PAD"); var ts = Slot(rr, "TORCHWOOD");
                rr.BattleCards[ls].CooldownTicks = 0; var lp = rr.TryPlant(ls, 4, 2);
                rr.BattleCards[ts].CooldownTicks = 0; var tw = rr.TryPlant(ts, 4, 2);
                FinishMower(rr, 2); FinishMower(rr, 3);
                var (th, tState) = TopPlantAt(rr, 4, 2);
                var (dh, d8) = SpawnAt(rs, rr, "Z_15", 780f, 2);
                var dg = 0; while (d8 != null && d8.DolphinPhase != DolphinRiderPhase.Riding && dg++ < 600) rr.Step();
                dg = 0; while (d8 != null && d8.DolphinPhase != DolphinRiderPhase.InJump && dg++ < 700) rr.Step();
                dg = 0; while (d8 != null && d8.DolphinPhase == DolphinRiderPhase.InJump && dg++ < 500) rr.Step();
                Check("3-8 WITHOUT TallNut: Z_15 still jumps the first plant (LilyPad+Torchwood top) and lands in WALKING_IN_POOL beyond it; not blocked/Falling",
                    lp && tw && th != 0 && tState?.Definition.LegacyId == "TORCHWOOD" && d8 != null && d8.DolphinPhase == DolphinRiderPhase.WalkingInPool &&
                    d8.Phase == ActorPhase.Walking && !d8.Falling && Math.Abs(d8.Altitude) < 0.001f && d8.X < tState!.X - 80f && d8.X > tState.X - 150f,
                    "lp=" + lp + " tw=" + tw + " x=" + F(d8?.X ?? -1) + " plantX=" + F(tState?.X ?? -1) + " phase=" + d8?.DolphinPhase + " alt=" + F(d8?.Altitude ?? -1) + " jumpTicks=" + dg);
                await Frames(3); await Shot("reg_38_dolphin_jumps_first_plant_no_tallnut");
                KillAliveZombies(rr);
            }
            if (spec.Id == "3-9")
            {
                FreezeWaves(rr);
                SetFld(rr, "_battleSun", 5000);
                rr.BattleCards[Slot(rr, "TALL_NUT")].CooldownTicks = 0;
                var tallOk = rr.TryPlant(Slot(rr, "TALL_NUT"), 3, 0);
                var (tallH, tallS) = PlantAt(rr, 3, 0);
                Check("3-9 pool regression: TALL_NUT still plants on land (col3,row0) with HP 8000, pool 24 ending TALL_NUT",
                    tallOk && tallH != 0 && tallS != null && tallS.Health == 8000 && tallS.Definition.LegacyId == "TALL_NUT", "ok=" + tallOk + " hp=" + tallS?.Health);
            }
            await Shot("regression_" + spec.Ordinal + "_" + spec.Id.Replace("-", "") + "_pool_battle");
            rs.QueueFree(); await Frames(3);
        }
    }
}
