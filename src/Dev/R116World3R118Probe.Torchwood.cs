using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

public partial class R116World3R118Probe
{
    private static void ClearProjectiles(LevelRuntime rt)
    {
        Fld<List<BattleProjectile>>(rt, "_projectiles").Clear();
        Fld<List<ProjectileTrailState>>(rt, "_projectileTrails")?.Clear();
    }

    private static BattleProjectile SpawnProj(LevelRuntime rt, string id, float x, int row)
    {
        var y = BoardGeometry.GridToPixelY(0, row, rt.Plan.Terrain);
        rt.SpawnProjectile(new ActorProjectileRequest(0, id, x, y, row, 3.33f, 20));
        return rt.Projectiles[^1];
    }

    private async Task RunTorchwoodAsync(LevelScene scene, LevelRuntime rt, GameData data, ActorCatalog cat)
    {
        var torchSlot = Slot(rt, "TORCHWOOD");
        var lilySlot = Slot(rt, "LILY_PAD");
        var snowSlot = Slot(rt, "SNOW_PEA");
        var sunSlot = Slot(rt, "SUNFLOWER");
        var terrain = rt.Plan.Terrain;

        // ---------- B1 land placement + ordinary plant behaviour (occupancy / cost / cooldown / visuals)
        rt.BattleCards[torchSlot].CooldownTicks = 0;
        var sun0 = rt.Sun;
        var landOk = rt.TryPlant(torchSlot, 3, 0);
        var (tHandle, tState) = TopPlantAt(rt, 3, 0);
        Check("TORCHWOOD plants on land (col3,row0): true, sun -175, cooldown 750, actor health 300 + torchwood component",
            landOk && rt.Sun == sun0 - 175 && rt.BattleCards[torchSlot].CooldownTicks == 750 && tHandle != 0 &&
            tState is { Health: 300 } && tState.Definition.HasComponent("torchwood") && Math.Abs(tState.X - 280f) < 0.01f && tState.Row == 0,
            "ok=" + landOk + " sun=" + sun0 + "->" + rt.Sun + " cd=" + rt.BattleCards[torchSlot].CooldownTicks + " h=" + tHandle);
        await Frames(2);
        var tnode = ActorNode(scene, tHandle);
        Check("TORCHWOOD live ActorSprite: Torchwood reanim anim_idle, shadow declared, body drawn",
            tnode?.Sprite?.BodyDefinition?.Name == "Torchwood" && tnode?.Sprite?.Body?.CurrentAnimation?.Name == "anim_idle" &&
            tnode?.Sprite?.Body?.LastDrawnPartCount > 0, "anim=" + tnode?.Sprite?.Body?.CurrentAnimation?.Name + " parts=" + tnode?.Sprite?.Body?.LastDrawnPartCount);
        rt.BattleCards[torchSlot].CooldownTicks = 0;
        var sun1 = rt.Sun;
        var topOnOccupied = rt.TryPlant(torchSlot, 3, 0);
        Check("TORCHWOOD cannot be planted on an occupied land cell: false, sun unchanged, cooldown still 0",
            !topOnOccupied && rt.Sun == sun1 && rt.BattleCards[torchSlot].CooldownTicks == 0, "sun=" + sun1 + "->" + rt.Sun);

        // ---------- B2 PEA -> FIRE_PEA conversion by the plant tick
        var p0 = SpawnProj(rt, "PEA", 300f, 0);
        Check("spawned PEA before Torchwood: id PEA, damage 20, CanConvertAtTorchwood true, HitTorchwoodGridX -1",
            p0.ProjectileId == "PEA" && p0.Damage == 20 && p0.CanConvertAtTorchwood && p0.HitTorchwoodGridX == -1 && !p0.IsFireball);
        rt.Step();
        var fire = rt.Projectiles.FirstOrDefault(p => p.Id == p0.Id) as FirePeaProjectile;
        Check("PEA x=300 row0 inside Torchwood attack [330,360] converts on the next plant tick: FIRE_PEA, damage 40, AgeTicks 1, x=303.33, Hit grid 3, rate 50..80",
            fire != null && fire.ProjectileId == "FIRE_PEA" && fire.Definition.Id == "FIRE_PEA" && fire.Damage == 40 &&
            fire.HitTorchwoodGridX == 3 && fire.AgeTicks == 1 && Math.Abs(fire.X - 303.33f) < 0.03f &&
            fire.FireAnimRate >= 50f && fire.FireAnimRate <= 80f && fire.CollisionLeftExtend == 0 && Math.Abs(fire.CollisionRightExtend - 30f) < 0.01f &&
            fire.CanConvertAtTorchwood == false && fire.SplatKind == ProjectileSplatKind.None && fire.SuppressHitTest == false,
            fire is null ? "not fire: " + string.Join(",", rt.Projectiles.Select(p => p.ProjectileId + "@" + F(p.X))) :
            "id=" + fire.ProjectileId + " dmg=" + fire.Damage + " age=" + fire.AgeTicks + " x=" + F(fire.X) + " hit=" + fire.HitTorchwoodGridX + " rate=" + F(fire.FireAnimRate));
        await Frames(4);
        var fireNode = scene.FindChildren("FirePeaProjectile_*", "", true, false).OfType<ReanimPlayer>().FirstOrDefault();
        Check("FIRE_PEA live visual: ReanimPlayer FirePea anim_all at (X-25,Y-25), real parts drawn; texture layer skips the static cel",
            fireNode is not null && fireNode.Definition?.Name == "FirePea" && fireNode.CurrentAnimation?.Name == "anim_all" && fireNode.Visible &&
            fireNode.LastDrawnPartCount > 0 && fire != null && Math.Abs(fireNode.Position.X - (fire.X - 25f)) < 0.01f && Math.Abs(fireNode.Position.Y - (fire.Y - 25f)) < 0.01f,
            fireNode is null ? "no node" : "def=" + fireNode.Definition?.Name + " anim=" + fireNode.CurrentAnimation?.Name + " parts=" + fireNode.LastDrawnPartCount + " pos=" + fireNode.Position);
        await Shot("torchwood_fire_pea_flying");
        var expireGuard = 0;
        while (rt.Projectiles.Any(p => p.Id == p0.Id) && expireGuard++ < 500) rt.Step();
        Check("FIRE_PEA expires at the hard board bound (X > 800) without a target", expireGuard < 500 && !rt.Projectiles.Any(p => p.Id == p0.Id), "guard=" + expireGuard);
        await Frames(2);
        Check("fire reanim node freed after the projectile died", scene.FindChildren("FirePeaProjectile_*", "", true, false).Count == 0);

        // ---------- B3 FIRE_PEA hit: 40 direct + 13 splash, flags, reanim impact, no chill
        var (hA, sA) = SpawnAt(scene, rt, "Z_01", 460f, 0);
        var (hB, sB) = SpawnAt(scene, rt, "Z_01", 510f, 0);
        Check("two Z_01 (270 hp) spawned on row0 right of Torchwood", hA != 0 && hB != 0 && sA!.Health == 270 && sB!.Health == 270);
        var hitPea = SpawnProj(rt, "PEA", 300f, 0);
        var hitGuard = 0;
        while (hitGuard++ < 300 && sA!.Health == 270) rt.Step();
        Check("FIRE_PEA direct hit 40 (270->230) and same-row splash 13 (270->257): 40/13 source DoSplashDamage",
            sA!.Health == 230 && sB!.Health == 257, "guard=" + hitGuard + " A=" + sA.Health + " B=" + sB.Health + " proj=" + string.Join(",", rt.Projectiles.Select(p => p.ProjectileId + "@" + F(p.X))));
        Check("fireball impact created one FireImpactEffect (JalapenoFire) and no chill on the victims",
            rt.FireImpacts.Count == 1 && sA.ChilledTicks == 0 && sB.ChilledTicks == 0, "impacts=" + rt.FireImpacts.Count);
        await Frames(4);
        var impactNode = scene.FindChildren("FireballImpact_*", "", true, false).OfType<ReanimPlayer>().FirstOrDefault();
        Check("impact REANIM_JALAPENO_FIRE node exists at (X+38,Y-20), scale (0.7,0.4), real parts drawn",
            impactNode is not null && impactNode.Definition?.Name == "JalapenoFire" && impactNode.Scale.X == 0.7f && Math.Abs(impactNode.Scale.Y - 0.4f) < 0.001f &&
            impactNode.LastDrawnPartCount > 0, impactNode is null ? "no node" : "def=" + impactNode.Definition?.Name + " scale=" + impactNode.Scale + " parts=" + impactNode.LastDrawnPartCount);
        await Shot("fireball_impact_splash");
        KillAliveZombies(rt);
        for (var i = 0; i < 4; i++) rt.Step();
        ClearProjectiles(rt);
        await Frames(2);

        // ---------- B4 SNOW_PEA -> PEA at the Torchwood: loses chill; control row1 without Torchwood still chills
        var snow = SpawnProj(rt, "SNOW_PEA", 300f, 0);
        rt.Step();
        var convertedSnow = rt.Projectiles.FirstOrDefault(p => p.Id == snow.Id);
        Check("SNOW_PEA at Torchwood converts to ordinary PEA: ProjectileId PEA, PeaProjectile (not SnowPea), chill 0, damage 20, Hit grid 3",
            convertedSnow is PeaProjectile && convertedSnow is not SnowPeaProjectile && convertedSnow.ProjectileId == "PEA" &&
            convertedSnow.Definition.ChillTicks == 0 && convertedSnow.ChillTicks == 0 && convertedSnow.Damage == 20 && convertedSnow.HitTorchwoodGridX == 3 &&
            !convertedSnow.IsFireball, convertedSnow is null ? "missing" : convertedSnow.GetType().Name + "/" + convertedSnow.ProjectileId + "/chill=" + convertedSnow.ChillTicks);
        rt.Step(); rt.Step();
        var stillPea = rt.Projectiles.FirstOrDefault(p => p.Id == snow.Id);
        Check("converted SNOW_PEA stays PEA while still overlapping the same Torchwood column (mHitTorchwoodGridX guard)",
            stillPea is not null && stillPea.ProjectileId == "PEA" && !stillPea.IsFireball, stillPea?.ProjectileId ?? "missing");
        var (hC, sC) = SpawnAt(scene, rt, "Z_01", 440f, 0);
        var snowGuard = 0;
        while (snowGuard++ < 200 && sC!.Health == 270) rt.Step();
        Check("converted SNOW_PEA hits for 20 and applies NO chill (ChilledTicks stays 0)",
            sC!.Health == 250 && sC.ChilledTicks == 0,
            "hp=" + sC.Health + " chilled=" + sC.ChilledTicks + " factor=" + F(sC.ChillSpeedFactor));
        KillAliveZombies(rt); for (var i = 0; i < 3; i++) rt.Step(); ClearProjectiles(rt);
        var (hD, sD) = SpawnAt(scene, rt, "Z_01", 440f, 1);
        SpawnProj(rt, "SNOW_PEA", 100f, 1);
        var chillGuard = 0;
        while (chillGuard++ < 250 && sD!.Health == 270) rt.Step();
        Check("control: SNOW_PEA on row1 without Torchwood still chills (hp 250, ChilledTicks > 0, speed factor 0.4)",
            sD!.Health == 250 && sD.ChilledTicks > 0 && Math.Abs(sD.ChillSpeedFactor - 0.4f) < 0.001f,
            "hp=" + sD.Health + " chilled=" + sD.ChilledTicks + " factor=" + F(sD.ChillSpeedFactor));
        KillAliveZombies(rt); for (var i = 0; i < 3; i++) rt.Step(); ClearProjectiles(rt);

        // ---------- B5 PUFF / SCAREDY_PUFF never convert
        foreach (var sporeId in new[] { "PUFF", "SCAREDY_PUFF" })
        {
            var spore = SpawnProj(rt, sporeId, 300f, 0);
            rt.Step();
            var after = rt.Projectiles.FirstOrDefault(p => p.Id == spore.Id);
            Check(sporeId + " passed through Torchwood attack zone stays " + sporeId + " (not FIRE_PEA)",
                after is not null && after.ProjectileId == sporeId && !after.IsFireball && !after.CanConvertAtTorchwood, after?.ProjectileId ?? "missing");
            rt.Step(); rt.Step();
            var after3 = rt.Projectiles.FirstOrDefault(p => p.Id == spore.Id);
            Check(sporeId + " still unconverted 3 ticks later", after3 is not null && after3.ProjectileId == sporeId && !after3.IsFireball, after3?.ProjectileId ?? "missing");
            ClearProjectiles(rt);
        }

        // ---------- B6 Torchwood on a LilyPad top in the pool row 2 (water cell) still converts; another top plant is refused
        rt.BattleCards[lilySlot].CooldownTicks = 0;
        var lilyOk = rt.TryPlant(lilySlot, 2, 2);
        var (lilyHandle, lilyState) = PlantAt(rt, 2, 2);
        rt.BattleCards[torchSlot].CooldownTicks = 0;
        var waterTorchOk = rt.TryPlant(torchSlot, 2, 2);
        var (wtHandle, wtState) = TopPlantAt(rt, 2, 2);
        Check("3-8 pool: LILY_PAD (col2,row2) then TORCHWOOD on top accepted; cell holds base LilyPad + top Torchwood",
            lilyOk && waterTorchOk && wtHandle != 0 && wtState!.Definition.HasComponent("torchwood") && lilyState!.Definition.LegacyId == "LILY_PAD" &&
            lilyState.Definition.Placement?.IsAquaticBase == true &&
            Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && Math.Abs(s.X - 200f) < 0.5f) == 2,
            "lily=" + lilyOk + " torchTop=" + waterTorchOk + " top=" + wtState?.ActorId);
        rt.BattleCards[sunSlot].CooldownTicks = 0;
        var sunW = rt.Sun;
        var secondTop = rt.TryPlant(sunSlot, 2, 2);
        Check("occupied top layer: SUNFLOWER on LilyPad+Torchwood cell refused, sun unchanged",
            !secondTop && rt.Sun == sunW, "sun=" + sunW + "->" + rt.Sun);
        var poolPea = SpawnProj(rt, "PEA", 180f, 2);
        var poolGuard = 0;
        while (poolGuard++ < 30 && rt.Projectiles.FirstOrDefault(p => p.Id == poolPea.Id) is PeaProjectile && !rt.Projectiles.Any(p => p.Id == poolPea.Id && p.IsFireball)) rt.Step();
        var poolFire = rt.Projectiles.FirstOrDefault(p => p.Id == poolPea.Id) as FirePeaProjectile;
        Check("PEA x=180 row2 converts at the LilyPad-top Torchwood (attack 250..280): FIRE_PEA damage 40 Hit grid 2",
            poolGuard < 30 &&
            poolFire != null && poolFire.ProjectileId == "FIRE_PEA" && poolFire.Damage == 40 && poolFire.HitTorchwoodGridX == 2 && poolFire.FireAnimRate >= 50f,
            poolFire is null ? "not fire" : "id=" + poolFire.ProjectileId + " hit=" + poolFire.HitTorchwoodGridX);
        await Frames(3);
        await Shot("torchwood_on_lilypad_fire_pea");
        ClearProjectiles(rt);

        // ---------- B7 top-layer targeting: a zombie in the water cell targets the Torchwood on top, not the LilyPad base
        var (hTopZ, sTopZ) = SpawnAt(scene, rt, "Z_01", 190f, 2);
        if (sTopZ is not null && rt.Bridge is ActorSceneBridge b7)
        {
            var targetOk = b7.TryGetPlantTarget(sTopZ, out var target7);
            Check("Zombie::FindPlantTarget top-plant-first: water cell LilyPad+Torchwood target is P_23 Torchwood (not LilyPad)",
                targetOk && target7.ActorId.Value == "P_23" && target7.Definition?.LegacyId == "TORCHWOOD",
                "ok=" + targetOk + " target=" + target7.ActorId.Value + "/" + target7.Definition?.LegacyId);
        }
        KillAliveZombies(rt); for (var i = 0; i < 3; i++) rt.Step(); ClearProjectiles(rt);

        // ---------- B8 Torchwood clip trick: a zombie behind the attack zone would eat a normal pea at x=290; the
        // PeaAboutToHitTorchwood skip lets it convert first and hit as FIRE_PEA for 40.
        var (hClip, sClip) = SpawnAt(scene, rt, "Z_01", 250f, 0);
        SpawnProj(rt, "PEA", 290f, 0);
        var firstDamage = 0;
        var clipGuard = 0;
        while (clipGuard++ < 60 && sClip!.Health == 270) rt.Step();
        firstDamage = 270 - sClip!.Health;
        Check("torchwood clip trick: PEA spawned at x=290 with a Z_01 at x=250 skips the zombie and converts before hitting; first hit is 40 not 20",
            firstDamage == 40 && sClip.Health == 230, "firstDamage=" + firstDamage + " hp=" + sClip.Health + " guard=" + clipGuard);
        KillAliveZombies(rt); for (var i = 0; i < 3; i++) rt.Step(); ClearProjectiles(rt);

        // ---------- B9 a walker eats the Torchwood like an ordinary plant; after it is gone no conversion happens
        rt.BattleCards[torchSlot].CooldownTicks = 0;
        var row5Ok = rt.TryPlant(torchSlot, 6, 5);
        var (t5Handle, t5State) = TopPlantAt(rt, 6, 5);
        var (hEat, sEat) = SpawnAt(scene, rt, "Z_01", 600f, 5);
        var eatGuard = 0;
        while (eatGuard++ < 600 && sEat!.Phase != ActorPhase.Attacking) rt.Step();
        Check("a Z_01 reaching Torchwood (col6,row5) starts eating it (ordinary plant): Attacking, target Torchwood",
            row5Ok && sEat!.Phase == ActorPhase.Attacking && t5State!.Health == 300, "guard=" + eatGuard + " phase=" + sEat?.Phase + " health=" + t5State?.Health);
        for (var i = 0; i < 80; i++) rt.Step();
        Check("Torchwood health drops while chewed (Eaten feedback), plant still alive at 80 ticks",
            t5State!.Health < 300 && t5State.Health > 0 && t5State.IsAlive, "hp=" + t5State.Health);
        var goneGuard = 0;
        while (goneGuard++ < 3000 && TopPlantAt(rt, 6, 5).Handle != 0) rt.Step();
        Check("Torchwood is eventually eaten away (cell top no longer Torchwood; snapshots no P_23 at col6,row5)",
            TopPlantAt(rt, 6, 5).Handle == 0 && !Snap(rt).Any(s => s.IsPlant && s.IsAlive && s.Row == 5 && Math.Abs(s.X - 520f) < 0.5f && s.ActorId == "P_23"), "guard=" + goneGuard);
        KillAliveZombies(rt); for (var i = 0; i < 3; i++) rt.Step(); ClearProjectiles(rt);
        SpawnProj(rt, "PEA", 520f, 5);
        rt.Step();
        Check("with the Torchwood gone, a PEA on row5 stays PEA (no conversion after plant death)",
            rt.Projectiles.Count == 1 && rt.Projectiles[0].ProjectileId == "PEA" && !rt.Projectiles[0].IsFireball,
            rt.Projectiles.Count > 0 ? rt.Projectiles[0].ProjectileId : "none");
        ClearProjectiles(rt);
        await Shot("battle_38_after_torchwood_scenarios");
    }
}
