using System;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r60 combat rules pinned to local EN 1.0.0.1051 evidence:
///   Zombie::Initialize 0x522d30..0x522d4c PRE_VAULT attack rect (-29,0,70,115);
///   GetZombieAttackRect 0x532140; FindPlantTarget 0x52e80f overlap >= 20;
///   Plant::FindTargetZombie POLEVAULTER post-vault mine rect inset 40;
///   EffectedByDamage OffGround bit (16) for Vaulting; awake-only chew immunity.
/// </summary>
public class R60CombatRulesTests
{
    private static readonly ActorCatalog Catalog = ActorCatalog.LoadEmbedded();

    private static ActorInstance Spawn(string id, IActorHost host, float x = 400f, long handle = 1)
    {
        // y is irrelevant to horizontal FindPlantTarget geometry; row 2 for all.
        return ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, x, 280f, 2, 0, true, host);
    }

    [Fact]
    public void Data_WideAttackRect_ForPlainAndArmoredZombies_AndDefaultForFootballDancerBackup()
    {
        foreach (var id in new[] { "Z_01", "Z_02", "Z_03", "Z_04", "Z_06", "Z_07" })
        {
            var d = Catalog.Get(id);
            Assert.NotNull(d.Melee);
            Assert.Equal((20f, 50f, 36f, 42f), (d.Melee!.AttackLeft, d.Melee.AttackWidth, d.Melee.BodyLeft, d.Melee.BodyWidth));
        }
        var football = Catalog.Get("Z_08");
        Assert.Equal((50f, 20f, 50f, 57f), (football.Melee!.AttackLeft, football.Melee.AttackWidth, football.Melee.BodyLeft, football.Melee.BodyWidth));
        foreach (var id in new[] { "Z_09", "Z_10" })
        {
            var d = Catalog.Get(id);
            Assert.Null(d.Melee); // constructor default (50,0,20,115)
            var z = Spawn(id, new NullActorHost(1u), 400f);
            var rect = ZombieAttackRules.GetAttackRect(z);
            Assert.Equal((50f, 20f, 115f), rect);
        }
        var vault = Catalog.Get("Z_05").Vault!;
        Assert.Equal((-29f, 70f, 115f, 40f), (vault.PreVaultAttackLeft, vault.PreVaultAttackWidth, vault.PreVaultAttackHeight, vault.PointBlankAttackInsetLeft));
    }

    [Fact]
    public void WideAttackRect_WallnutBoundaries_AreMinus30AndPlus40AroundPlantOrigin()
    {
        var host = new NullActorHost(2u);
        var z = Spawn("Z_01", host, 400f);
        const float px = 400f;
        // z right of plant: gap = z-p: stop at +30 (overlap 20), +31 fails.
        z.X = px + 30f;
        Assert.Equal(20f, ZombieAttackRules.PlantOverlap(z, px), 3);
        Assert.True(ZombieAttackRules.OverlapsPlantForTarget(z, px));
        z.X = px + 31f;
        Assert.Equal(19f, ZombieAttackRules.PlantOverlap(z, px), 3);
        Assert.False(ZombieAttackRules.OverlapsPlantForTarget(z, px));
        // z left of plant: overlap 20 at p-40, fails at p-41 (d=p-z: +40 / +41).
        z.X = px - 40f;
        Assert.Equal(20f, ZombieAttackRules.PlantOverlap(z, px), 3);
        Assert.True(ZombieAttackRules.OverlapsPlantForTarget(z, px));
        z.X = px - 41f;
        Assert.Equal(19f, ZombieAttackRules.PlantOverlap(z, px), 3);
        Assert.False(ZombieAttackRules.OverlapsPlantForTarget(z, px));
        // mX is truncate(mPosX): fractional 30.99 still uses mX=430.
        z.X = px + 30.99f;
        Assert.True(ZombieAttackRules.OverlapsPlantForTarget(z, px));
        z.X = px + 31.01f;
        Assert.False(ZombieAttackRules.OverlapsPlantForTarget(z, px));
    }

    [Fact]
    public void DefaultAttackRect_NarrowFootballDancer_CannotStartEatingBeforeReachingPlant()
    {
        var host = new NullActorHost(3u);
        const float px = 400f;
        foreach (var id in new[] { "Z_08", "Z_09", "Z_10" })
        {
            var z = Spawn(id, host, px);
            z.X = px; // overlap = 20 exactly -> hit
            Assert.True(ZombieAttackRules.OverlapsPlantForTarget(z, px), id);
            z.X = px + 1f; // overlap 19 -> not yet
            Assert.False(ZombieAttackRules.OverlapsPlantForTarget(z, px), id);
            z.X = px - 40f;
            Assert.True(ZombieAttackRules.OverlapsPlantForTarget(z, px), id);
            z.X = px - 41f;
            Assert.False(ZombieAttackRules.OverlapsPlantForTarget(z, px), id);
            // The old legacy window let these start at +60 / -20: assert those are gone.
            z.X = px + 60f;
            Assert.False(ZombieAttackRules.OverlapsPlantForTarget(z, px), id);
        }
    }

    [Fact]
    public void PoleVaulter_PreVault_UsesMinus29Width70Rect_TriggerAtPlantPlus79_Not109()
    {
        var host = new NullActorHost(4u);
        const float px = 400f;
        var z = Spawn("Z_05", host, px + 79f);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.False(z.Vaulted);
        Assert.Equal((-29f, 70f, 115f), ZombieAttackRules.GetAttackRect(z));
        Assert.Equal((-29f, 41f), (ZombieAttackRules.GetWorldAttackSpan(z).Left - z.X, ZombieAttackRules.GetWorldAttackSpan(z).Right - z.X));
        Assert.Equal(20f, ZombieAttackRules.PlantOverlap(z, px), 3);
        Assert.True(ZombieAttackRules.OverlapsPlantForTarget(z, px)); // zX=p+79, attack [p+50,p+120] vs [p+10,p+70] = 20
        z.X = px + 80f;
        Assert.Equal(19f, ZombieAttackRules.PlantOverlap(z, px), 3);
        Assert.False(ZombieAttackRules.OverlapsPlantForTarget(z, px));
        // After landing the original sets (50,0,20,115): z=p-70 is well outside (p-70 attack [p-20,p]) vs [p+10,p+70] = -20.
        z.Vaulted = true;
        z.X = px - 70f;
        Assert.Equal((50f, 20f, 115f), ZombieAttackRules.GetAttackRect(z));
        Assert.Equal((px - 20f, px), ZombieAttackRules.GetWorldAttackSpan(z));
        Assert.False(ZombieAttackRules.OverlapsPlantForTarget(z, px));
        z.X = px;
        Assert.True(ZombieAttackRules.OverlapsPlantForTarget(z, px));
    }

    [Fact]
    public void PotatoMine_PointBlank_PostVaultInset40_LandingDoesNotExplode_NormalAndEatingStillDo()
    {
        var host = new NullActorHost(5u);
        const float px = 400f;
        var vault = Spawn("Z_05", host, px - 70f, handle: 11);
        vault.Vaulted = true;
        var (left, right) = ZombieAttackRules.GetPointBlankAttackSpan(vault, px, px + 55f);
        Assert.Equal((px + 40f, px + 55f), (left, right));
        // Landing at p-70: body [p-34,p+8] vs shrunk [p+40,p+55] = -32; extraRange 30 still fails (-32 < -30).
        Assert.Equal(-32f, ZombieAttackRules.PointBlankOverlap(vault, left, right), 3);
        Assert.True(ZombieAttackRules.PointBlankOverlap(vault, left, right) < -30f);
        // While still vaulting or pre-vault the mine skips it entirely.
        vault.Vaulted = false;
        Assert.True(ZombieAttackRules.IsPointBlankExcluded(vault));
        vault.Vaulted = true;
        vault.Phase = ActorPhase.Vaulting;
        Assert.True(ZombieAttackRules.IsPointBlankExcluded(vault));
        vault.Phase = ActorPhase.Walking;
        Assert.False(ZombieAttackRules.IsPointBlankExcluded(vault));
        // A post-vault vaulter that has walked closer still overlaps [p+40,p+55] (body [p+11,p+53]).
        vault.X = px - 25f;
        Assert.True(ZombieAttackRules.PointBlankOverlap(vault, left, right) >= 0f);
        // Plain zombie eating in front of the mine at p+45: body [p+81,p+123] overlaps by -26 >= -30 -> hit.
        var plain = Spawn("Z_01", host, px + 45f, handle: 12);
        plain.Phase = ActorPhase.Attacking;
        var po = ZombieAttackRules.PointBlankOverlap(plain, px, px + 55f);
        Assert.Equal(-26f, po, 3);
        Assert.True(po >= -30f);
        // The same positioned eating Football zombie has the wider body [p+95,p+152] (Football body [50,107]): overlap -40 < -30 -> not hit.
        var football = Spawn("Z_08", host, px + 45f, handle: 13);
        football.Phase = ActorPhase.Attacking;
        var fo = ZombieAttackRules.PointBlankOverlap(football, px, px + 55f);
        Assert.Equal(-40f, fo, 3);
        Assert.True(fo < -30f);
        Assert.False(ZombieAttackRules.IsPointBlankExcluded(football));
    }

    [Fact]
    public void DamageRangeFlags_Projectiles_AndEffectedByDamage_VaultOnlyOffGround()
    {
        Assert.Equal(DamageRangeFlags.Ground, Catalog.GetProjectile("PEA").RangeFlags);
        Assert.Equal(DamageRangeFlags.Ground, Catalog.GetProjectile("SNOW_PEA").RangeFlags);
        Assert.Equal(DamageRangeFlags.Ground | DamageRangeFlags.Dog, Catalog.GetProjectile("PUFF").RangeFlags);
        Assert.Equal(1, (int)DamageRangeFlags.Ground);
        Assert.Equal(8, (int)DamageRangeFlags.Dog);
        Assert.Equal(16, (int)DamageRangeFlags.OffGround);
        Assert.Equal(127, (int)DamageRangeFlags.All);
        // Ground projectiles (1) and mushroom/fume (9) never hit a Vaulting zombie; Potato mine 77 neither.
        foreach (var flags in new[] { DamageRangeFlags.Ground, DamageRangeFlags.Ground | DamageRangeFlags.Dog, (DamageRangeFlags)77, (DamageRangeFlags)33 })
            Assert.False(CombatEligibility.EffectedByDamage(ActorPhase.Vaulting, false, flags), flags.ToString());
        // Cherry/Doom 127 (and any explicit OffGround 16/17) can hit Vaulting.
        foreach (var flags in new[] { DamageRangeFlags.All, DamageRangeFlags.OffGround, DamageRangeFlags.Ground | DamageRangeFlags.OffGround })
            Assert.True(CombatEligibility.EffectedByDamage(ActorPhase.Vaulting, false, flags), flags.ToString());
        // After landing / any other phase, ground attacks work again.
        Assert.True(CombatEligibility.EffectedByDamage(ActorPhase.Walking, false, DamageRangeFlags.Ground));
        Assert.True(CombatEligibility.EffectedByDamage(ActorPhase.Attacking, false, DamageRangeFlags.Ground));
        // Mind-controlled: excluded unless ONLY_MINDCONTROLLED bit7 is set.
        Assert.False(CombatEligibility.EffectedByDamage(ActorPhase.Walking, true, DamageRangeFlags.All));
        Assert.True(CombatEligibility.EffectedByDamage(ActorPhase.Walking, true, DamageRangeFlags.OnlyMindControlled | DamageRangeFlags.Ground));
        Assert.False(CombatEligibility.EffectedByDamage(ActorPhase.Walking, false, DamageRangeFlags.OnlyMindControlled | DamageRangeFlags.Ground));
        Assert.True(CombatEligibility.EffectedByDamage(ActorPhase.Vaulting, true, DamageRangeFlags.OnlyMindControlled | DamageRangeFlags.OffGround));
        Assert.False(CombatEligibility.EffectedByDamage(ActorPhase.Vaulting, true, DamageRangeFlags.OnlyMindControlled));
    }

    [Fact]
    public void AwakeChewImmune_DataAndDamageGate_DoesNotUseCanBeEaten_AndSleepingMushroomsAreEdible()
    {
        foreach (var id in new[] { "P_03", "P_13", "P_15", "P_16", "P_21" }) // r116 3-6: JALAPENO joins the awake-chew-immune list (EatPlant 7058)
            Assert.True(Catalog.Get(id).AwakeChewImmune, id);
        foreach (var id in new[] { "P_04", "P_05", "P_14", "P_18", "P_22" })
            Assert.False(Catalog.Get(id).AwakeChewImmune, id);
        // Cherry on a day host: awake, immune, still targetable (CanBeEaten untouched).
        var day = new NullActorHost(6u) { IsNight = false };
        var cherry = Spawn("P_03", day, 400f, 21);
        Assert.False(cherry.Sleeping);
        Assert.True(cherry.CanBeEaten);
        Assert.True(cherry.IsAwakeChewImmune);
        var eventsBefore = day.Events.Count;
        Assert.False(ActorSimulation.ApplyDamage(cherry, 4, DamageKind.Eaten, day));
        Assert.Equal(300, cherry.Health);
        Assert.Equal(eventsBefore, day.Events.Count); // rejected before report
        // Normal plant takes the same bite (sanity). ActorSimulation.ApplyDamage returns died, not applied.
        var nut = Spawn("P_04", day, 400f, 22);
        var nutHp = nut.Health;
        Assert.False(ActorSimulation.ApplyDamage(nut, 4, DamageKind.Eaten, day));
        Assert.Equal(nutHp - 4, nut.Health);
        // Night mushrooms awake: immune; CanBeEaten stays true; Eaten rejected.
        var night = new NullActorHost(7u) { IsNight = true };
        foreach (var id in new[] { "P_13", "P_15", "P_16" })
        {
            var p = Spawn(id, night, 400f, 31);
            Assert.False(p.Sleeping);
            Assert.True(p.CanBeEaten);
            Assert.True(p.IsAwakeChewImmune, id);
            var hpBefore = p.Health;
            Assert.False(ActorSimulation.ApplyDamage(p, 4, DamageKind.Eaten, night), id);
            Assert.Equal(hpBefore, p.Health);
        }
        // Day asleep mushrooms are ordinary edible plants: awake gate false, bite lands.
        foreach (var id in new[] { "P_13", "P_15", "P_16" })
        {
            var p = Spawn(id, day, 400f, 41);
            Assert.True(p.Sleeping);
            Assert.True(p.CanBeEaten);
            Assert.False(p.IsAwakeChewImmune, id);
            var hpBefore = p.Health;
            Assert.False(ActorSimulation.ApplyDamage(p, 4, DamageKind.Eaten, day), id);
            Assert.Equal(hpBefore - 4, p.Health);
        }
    }

    [Fact]
    public void ExplosionComponents_ReadDamageRangeFlags_FromData()
    {
        int Flags(string plantId, string type) =>
            Catalog.Get(plantId).FindComponent(type)!.GetInt("damageRangeFlags", -1);
        Assert.Equal(127, Flags("P_03", "fuseExplosion"));
        Assert.Equal(127, Flags("P_16", "doomBlast"));
        Assert.Equal(77, Flags("P_05", "proximityMine"));
    }
}
