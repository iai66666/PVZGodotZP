using System;
using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r41-armor: local 1.0.0.1051 armor classes, layered HP and hit-foley routing.
/// Evidence: work/pvz_research/rebuild/source-armor-r41-evidence/ghidra_r41_dis1.txt,
/// ghidra_r41_foley1.txt, ghidra_r41_armor1.txt and work/pvz_research/rebuild/source-armor-r41.md.
/// </summary>
public class ArmorR41Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance Spawn(string id, NullActorHost host, long handle = 1) =>
        ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, 700f, 280f, 2, 0, false, host);

    [Theory]
    // actorId, helmetType, shieldType, helmetHealth, shieldHealth (Zombie::Initialize 0x522580)
    [InlineData("Z_02", 1, 0, 370, 0)]   // traffic cone
    [InlineData("Z_03", 2, 0, 1100, 0)]  // pail
    [InlineData("Z_06", 0, 2, 0, 150)]   // newspaper shield
    [InlineData("Z_07", 0, 1, 0, 1100)]  // screen door shield
    [InlineData("Z_08", 3, 0, 1400, 0)]  // football helmet
    [InlineData("Z_18", 4, 0, 100, 0)]   // digger hardhat
    [InlineData("Z_22", 0, 3, 0, 500)]   // ladder shield
    [InlineData("Z_28", 8, 0, 1100, 0)]  // wall-nut head
    [InlineData("Z_32", 9, 0, 2200, 0)]  // tall-nut head
    public void ArmorData_CarriesOriginalHelmetAndShieldClasses(string id, int helmetType, int shieldType,
        int helmetHealth, int shieldHealth)
    {
        var armor = Catalog.Get(id).FindComponent("armor");
        Assert.NotNull(armor);
        Assert.Equal(helmetType, armor!.GetInt("helmetType", 0));
        Assert.Equal(shieldType, armor.GetInt("shieldType", 0));
        Assert.Equal(helmetHealth, armor.GetInt("helmetHealth", 0));
        Assert.Equal(shieldHealth, armor.GetInt("shieldHealth", 0));

        var host = new NullActorHost(11u);
        var actor = Spawn(id, host);
        Assert.Equal(helmetType, actor.HelmetType);
        Assert.Equal(shieldType, actor.ShieldType);
        Assert.Equal(helmetType, actor.ActiveHelmetType);
        Assert.Equal(shieldType, actor.ActiveShieldType);
        // Layered HP: armor pools are independent of the body pool.
        Assert.Equal(Catalog.Get(id).Health, actor.MaxHealth);
        Assert.Equal(helmetHealth, actor.HelmetMaxHealth);
        Assert.Equal(shieldHealth, actor.ShieldMaxHealth);
    }

    [Fact]
    public void ArmorData_ConeHasHelmetOnly_BucketHasPailClass_ScreenDoorIsShieldDoorClass()
    {
        // The three user-facing cases. Screen door is a SHIELD (mShieldType +0xD8 = 1), NOT a
        // helmet; bucket is HELMTYPE_PAIL (2), not a shield class.
        Assert.Equal((1, 0), (Catalog.Get("Z_02").FindComponent("armor")!.GetInt("helmetType", 0),
            Catalog.Get("Z_02").FindComponent("armor")!.GetInt("shieldType", -1)));
        var bucket = Catalog.Get("Z_03").FindComponent("armor")!;
        Assert.Equal((2, 0), (bucket.GetInt("helmetType", 0), bucket.GetInt("shieldType", -1)));
        var door = Catalog.Get("Z_07").FindComponent("armor")!;
        Assert.Equal((0, 1), (door.GetInt("helmetType", -1), door.GetInt("shieldType", 0)));
        var plain = Catalog.Get("Z_01").FindComponent("armor")!;
        Assert.Equal((0, 0), (plain.GetInt("helmetType", 0), plain.GetInt("shieldType", 0)));
    }

    [Fact]
    public void ProjectileImpactCues_MatchLocalPlayImpactSound_0x46dd30()
    {
        // 0x46df21 MOV EAX,0x2e (PAIL) then RET at 0x46df30: no FOLEY_SPLAT.
        Assert.Equal(new[] { "shield_hit" }, ArmorFoley.ProjectileImpactCues(ArmorFoley.HelmetPail));
        // 0x46df89 MOV EAX,0x3a then falls through 0x46dfdb MOV EAX,1 (FOLEY_SPLAT).
        Assert.Equal(new[] { "plastichit", "hit" }, ArmorFoley.ProjectileImpactCues(ArmorFoley.HelmetTrafficCone));
        Assert.Equal(new[] { "plastichit", "hit" }, ArmorFoley.ProjectileImpactCues(ArmorFoley.HelmetFootball));
        Assert.Equal(new[] { "plastichit", "hit" }, ArmorFoley.ProjectileImpactCues(ArmorFoley.HelmetDigger));
        // Remaining helmet classes / no helmet only play FOLEY_SPLAT(1).
        foreach (var type in new[] { 0, 5, 6, 7, 8, 9 })
            Assert.Equal(new[] { "hit" }, ArmorFoley.ProjectileImpactCues(type));
        Assert.Equal(new[] { "hit" }, ArmorFoley.ProjectileImpactCues(-1));
        Assert.Equal("hit", ArmorFoley.SplatCue);
        Assert.Equal("plastichit", ArmorFoley.PlasticHitCue);
        Assert.Equal("shield_hit", ArmorFoley.ShieldHitCue);
        Assert.Equal("newspaper_rip", ArmorFoley.NewspaperRipCue);
        // Same class→cue map is used by the Wall-nut Bowling helmet branch (before TakeHelmDamage).
        Assert.Equal("shield_hit", ArmorFoley.HelmetImpactCue(ArmorFoley.HelmetPail));
        Assert.Equal("plastichit", ArmorFoley.HelmetImpactCue(ArmorFoley.HelmetTrafficCone));
        Assert.Equal("plastichit", ArmorFoley.HelmetImpactCue(ArmorFoley.HelmetFootball));
        Assert.Equal("plastichit", ArmorFoley.HelmetImpactCue(ArmorFoley.HelmetDigger));
        Assert.Null(ArmorFoley.HelmetImpactCue(ArmorFoley.HelmetBobsled));
        Assert.Null(ArmorFoley.HelmetImpactCue(ArmorFoley.HelmetWallnut));
        Assert.Null(ArmorFoley.HelmetImpactCue(ArmorFoley.HelmetTallnut));
        // Ladder is a SHIELD class (mShieldType=3), not a helmet: its projectile impact samples
        // HelmetType 0 → plain hit, and its shield damage path adds shield_hit (DOOR/LADDER).
        Assert.Equal(new[] { "hit" }, ArmorFoley.ProjectileImpactCues(0));
        Assert.True(ArmorFoley.PlaysShieldHit(ArmorFoley.ShieldLadder, DamageFlags.None));
        Assert.False(ArmorFoley.PlaysShieldHit(ArmorFoley.ShieldNewspaper, DamageFlags.None));
    }

    [Fact]
    public void ShieldHitFoleyGate_MatchesTakeShieldDamage_0x530bc0()
    {
        // Bits keep the original DamageFlags bit positions.
        Assert.Equal(1, (int)DamageFlags.BypassShield);
        Assert.Equal(2, (int)DamageFlags.HitsShieldAndBody);
        Assert.Equal(8, (int)DamageFlags.DoesntCauseFlash);
        Assert.Equal(16, (int)DamageFlags.DoesntLeaveBody);

        Assert.True(ArmorFoley.PlaysShieldHit(ArmorFoley.ShieldDoor, DamageFlags.None));
        Assert.True(ArmorFoley.PlaysShieldHit(ArmorFoley.ShieldLadder, DamageFlags.None));
        // NEWSPAPER shield: never a per-hit foley in TakeShieldDamage (rip on DropShield only).
        Assert.False(ArmorFoley.PlaysShieldHit(ArmorFoley.ShieldNewspaper, DamageFlags.None));
        Assert.False(ArmorFoley.PlaysShieldHit(ArmorFoley.ShieldNone, DamageFlags.None));
        // (flags & 8) or (flags & 2) both suppress the recoil/sound branch.
        Assert.False(ArmorFoley.PlaysShieldHit(ArmorFoley.ShieldDoor, DamageFlags.DoesntCauseFlash));
        Assert.False(ArmorFoley.PlaysShieldHit(ArmorFoley.ShieldDoor, DamageFlags.HitsShieldAndBody));
        Assert.False(ArmorFoley.PlaysShieldHit(ArmorFoley.ShieldLadder, DamageFlags.DoesntCauseFlash));
        // Other bits do not suppress; BypassShield is excluded by the TakeDamage caller before
        // TakeShieldDamage is ever entered.
        Assert.True(ArmorFoley.PlaysShieldHit(ArmorFoley.ShieldDoor, DamageFlags.DoesntLeaveBody));
        Assert.True(ArmorFoley.PlaysShieldHit(ArmorFoley.ShieldLadder, DamageFlags.BypassShield));
    }

    [Fact]
    public void ConeHelmet_AbsorbsUntilZero_ThenClearsClass_OverflowReachesBody()
    {
        var host = new NullActorHost(21u);
        var cone = Spawn("Z_02", host);
        Assert.Equal((370, 270, 1, 0), (cone.HelmetHealth, cone.Health, cone.HelmetType, cone.ShieldType));

        Assert.False(ActorSimulation.ApplyDamage(cone, 100, DamageKind.Normal, host));
        Assert.Equal((270, 270, 1), (cone.HelmetHealth, cone.Health, cone.HelmetType));
        // TakeHelmDamage has no PlayFoley call (CALLEES 0x530fe0 = 0x473490, 0x530950, 0x530e30).
        Assert.Empty(host.Cues);

        // Damage 370: 270 absorbed helmet, 100 reaches the body; type becomes NONE.
        Assert.False(ActorSimulation.ApplyDamage(cone, 370, DamageKind.Normal, host));
        Assert.Equal((0, 170, 0, 0), (cone.HelmetHealth, cone.Health, cone.ActiveHelmetType, cone.HelmetType));
        // 270 -> 170 crosses the arm-drop threshold, so the ordinary DropArm "zombie_died" limb
        // cue is present; TakeHelmDamage itself contributed no armor-hit foley.
        Assert.DoesNotContain(host.Cues, c => c is "hit" or "plastichit" or "shield_hit");
        Assert.All(host.Cues, c => Assert.Equal("zombie_died", c));
        host.Cues.Clear();

        // Once the helmet class is cleared the next hit is an ordinary body hit.
        Assert.False(ActorSimulation.ApplyDamage(cone, 20, DamageKind.Normal, host));
        Assert.Equal((0, 150), (cone.HelmetHealth, cone.Health));
        Assert.Empty(host.Cues);
    }

    [Fact]
    public void Cone_BreakingHitKeepsPreHitClass_AndNextHitIsBody()
    {
        var host = new NullActorHost(22u);
        var cone = Spawn("Z_02", host);
        // Sample the snapshot BEFORE damage exactly like LevelRuntime.UpdateProjectiles does.
        Assert.Equal(1, cone.ActiveHelmetType);
        Assert.Equal(new[] { "plastichit", "hit" }, ArmorFoley.ProjectileImpactCues(cone.ActiveHelmetType));
        Assert.False(ActorSimulation.ApplyDamage(cone, 10, DamageKind.Normal, host)); // 370 -> 360
        Assert.False(ActorSimulation.ApplyDamage(cone, 360, DamageKind.Normal, host)); // breaks helmet
        Assert.Equal((0, 270, 0), (cone.HelmetHealth, cone.Health, cone.ActiveHelmetType));
        // The next hit samples zero and therefore uses the plain body impact cue.
        Assert.Equal(new[] { "hit" }, ArmorFoley.ProjectileImpactCues(cone.ActiveHelmetType));
        Assert.False(ActorSimulation.ApplyDamage(cone, 20, DamageKind.Normal, host));
        Assert.Equal((0, 250), (cone.HelmetHealth, cone.Health));
    }

    [Fact]
    public void BucketHelmet_IsPailClass_AndHelmetOnlyOverflowIsDiscarded()
    {
        var host = new NullActorHost(31u);
        var bucket = Spawn("Z_03", host);
        Assert.Equal((1100, 270, 2), (bucket.HelmetHealth, bucket.Health, bucket.HelmetType));
        // Wall-nut Bowling helmet path: TakeHelmDamage(900, 0) twice; overflow is discarded.
        Assert.Equal(900, ActorSimulation.ApplyHelmetOnlyDamage(bucket, 900, host));
        Assert.Equal((200, 270, 2), (bucket.HelmetHealth, bucket.Health, bucket.HelmetType));
        Assert.Empty(host.Cues);
        Assert.Equal(200, ActorSimulation.ApplyHelmetOnlyDamage(bucket, 900, host));
        Assert.Equal((0, 270, 0), (bucket.HelmetHealth, bucket.Health, bucket.HelmetType));
        Assert.Empty(host.Cues);
        // Helmet-only path is a no-op without a helmet; body never takes the overflow.
        Assert.Equal(0, ActorSimulation.ApplyHelmetOnlyDamage(bucket, 900, host));
        Assert.Equal(270, bucket.Health);
    }

    [Fact]
    public void Bucket_55thHitBreaksHelmetThenNextHitIsBody_WithLayeredHP()
    {
        var host = new NullActorHost(32u);
        var bucket = Spawn("Z_03", host);
        for (var hit = 1; hit <= 54; hit++)
        {
            Assert.Equal(new[] { "shield_hit" }, ArmorFoley.ProjectileImpactCues(bucket.ActiveHelmetType));
            Assert.False(ActorSimulation.ApplyDamage(bucket, 20, DamageKind.Normal, host));
            Assert.Equal((1100 - 20 * hit, 270, 2), (bucket.HelmetHealth, bucket.Health, bucket.HelmetType));
            Assert.Empty(host.Cues); // helmet foley is only emitted by the projectile impact path
        }
        // 55th: 20 helmet -> 0, no overflow. The impact sound would still be the pail shield_hit.
        Assert.Equal(2, bucket.ActiveHelmetType);
        Assert.False(ActorSimulation.ApplyDamage(bucket, 20, DamageKind.Normal, host));
        Assert.Equal((0, 270, 0), (bucket.HelmetHealth, bucket.Health, bucket.HelmetType));
        // 56th: body takes the hit; plain impact cue now.
        Assert.Equal(0, bucket.ActiveHelmetType);
        Assert.Equal(new[] { "hit" }, ArmorFoley.ProjectileImpactCues(bucket.ActiveHelmetType));
        Assert.False(ActorSimulation.ApplyDamage(bucket, 20, DamageKind.Normal, host));
        Assert.Equal((0, 250), (bucket.HelmetHealth, bucket.Health));
    }

    [Fact]
    public void ScreenDoor_TakesShieldHitFoleyInsideDamage_UntilShieldBreaks()
    {
        var host = new NullActorHost(41u);
        var door = Spawn("Z_07", host);
        Assert.Equal((1100, 0, 270, 1), (door.ShieldHealth, door.HelmetType, door.Health, door.ShieldType));
        // Projectile impact (helmet none) = splat; then TakeShieldDamage adds shield_hit for DOOR.
        Assert.Equal(new[] { "hit" }, ArmorFoley.ProjectileImpactCues(door.ActiveHelmetType));
        Assert.False(ActorSimulation.ApplyDamage(door, 20, DamageKind.Normal, host));
        Assert.Equal(new[] { "shield_hit" }, host.Cues.ToArray());
        Assert.Equal((1080, 270, 1), (door.ShieldHealth, door.Health, door.ShieldType));
        host.Cues.Clear();
        // 54 more hits: the last one (1100 -> 0) still plays shield_hit before DropShield.
        for (var hit = 0; hit < 54; hit++)
            Assert.False(ActorSimulation.ApplyDamage(door, 20, DamageKind.Normal, host));
        Assert.Equal((0, 270, 0, 0), (door.ShieldHealth, door.Health, door.ShieldType, door.HelmetType));
        Assert.Equal(54, host.Cues.Count(c => c == "shield_hit"));
        Assert.Equal(54, host.Cues.Count); // exactly 1 TakeShieldDamage cue per one of the 54 hits
        host.Cues.Clear();
        // No shield (type cleared): only the plain splat from projectile impact remains, never shield_hit.
        Assert.False(ActorSimulation.ApplyDamage(door, 20, DamageKind.Normal, host));
        Assert.Equal((0, 250), (door.ShieldHealth, door.Health));
        Assert.Empty(host.Cues);
        Assert.Equal(new[] { "hit" }, ArmorFoley.ProjectileImpactCues(door.ActiveHelmetType));
    }

    [Fact]
    public void ShieldFoley_RespectsBypassHitsShieldAndBody_DoesntCauseFlash_AndDoesntLeaveBody()
    {
        // BypassShield skips TakeShieldDamage entirely: no foley, shield intact, body reduced.
        var h1 = new NullActorHost(51u); var bypass = Spawn("Z_07", h1);
        Assert.False(ActorSimulation.ApplyDamage(bypass, 20, DamageKind.Normal, h1, DamageFlags.BypassShield));
        Assert.Equal((1100, 250), (bypass.ShieldHealth, bypass.Health));
        Assert.Empty(h1.Cues);
        // HitsShieldAndBody: shield absorbs, body also takes full damage, but no recoil/foley (flag 2).
        var h2 = new NullActorHost(52u); var both = Spawn("Z_07", h2);
        Assert.False(ActorSimulation.ApplyDamage(both, 20, DamageKind.Normal, h2, DamageFlags.HitsShieldAndBody));
        Assert.Equal((1080, 250, 1), (both.ShieldHealth, both.Health, both.ShieldType));
        Assert.Empty(h2.Cues);
        // DoesntCauseFlash (0x8): shield absorbs but no foley/recoil branch.
        var h3 = new NullActorHost(53u); var noFlash = Spawn("Z_07", h3);
        Assert.False(ActorSimulation.ApplyDamage(noFlash, 20, DamageKind.Normal, h3, DamageFlags.DoesntCauseFlash));
        Assert.Equal((1080, 270, 1), (noFlash.ShieldHealth, noFlash.Health, noFlash.ShieldType));
        Assert.Empty(h3.Cues);
        // DoesntLeaveBody alone does NOT suppress shield foley (bit 16 is not in the gate).
        var h4 = new NullActorHost(54u); var dnb = Spawn("Z_07", h4);
        Assert.False(ActorSimulation.ApplyDamage(dnb, 20, DamageKind.Normal, h4, DamageFlags.DoesntLeaveBody));
        Assert.Equal((1080, 270), (dnb.ShieldHealth, dnb.Health));
        Assert.Equal(new[] { "shield_hit" }, h4.Cues.ToArray());
    }

    [Fact]
    public void Newspaper_IsSilentShieldClass2_AndLadder_PlaysShieldHit()
    {
        var newspaperHost = new NullActorHost(61u); var newspaper = Spawn("Z_06", newspaperHost);
        Assert.Equal((150, 2), (newspaper.ShieldHealth, newspaper.ShieldType));
        Assert.False(ActorSimulation.ApplyDamage(newspaper, 20, DamageKind.Normal, newspaperHost));
        Assert.Equal((130, 270, 2), (newspaper.ShieldHealth, newspaper.Health, newspaper.ShieldType));
        Assert.Empty(newspaperHost.Cues); // NEWSPAPER has no per-hit shield foley
        Assert.False(ActorSimulation.ApplyDamage(newspaper, 130, DamageKind.Normal, newspaperHost));
        Assert.Equal((0, 270, 0), (newspaper.ShieldHealth, newspaper.Health, newspaper.ShieldType));
        // DropShield type NEWSPAPER plays FOLEY_NEWSPAPER_RIP (0x43) when the shield reaches zero.
        Assert.Equal(new[] { "newspaper_rip" }, newspaperHost.Cues.ToArray());

        var ladderHost = new NullActorHost(62u); var ladder = Spawn("Z_22", ladderHost);
        Assert.Equal((500, 3), (ladder.ShieldHealth, ladder.ShieldType));
        Assert.False(ActorSimulation.ApplyDamage(ladder, 20, DamageKind.Normal, ladderHost));
        Assert.Equal((480, 500), (ladder.ShieldHealth, ladder.Health));
        Assert.Equal(new[] { "shield_hit" }, ladderHost.Cues.ToArray());

        // Football / digger helmets are not shields: damaging them does not emit shield foley here.
        var footballHost = new NullActorHost(63u); var football = Spawn("Z_08", footballHost);
        Assert.Equal((1400, 3), (football.HelmetHealth, football.HelmetType));
        Assert.False(ActorSimulation.ApplyDamage(football, 20, DamageKind.Normal, footballHost));
        Assert.Equal(1380, football.HelmetHealth);
        Assert.Empty(footballHost.Cues);
    }

    [Fact]
    public void WaveHealthFormula_IsBodyPlusHelmetPlus20PercentShield_TruncatedPerZombie()
    {
        Assert.Equal(270, ArmorHealth.WaveHealth(270, 0, 0));
        Assert.Equal(640, ArmorHealth.WaveHealth(270, 370, 0));     // cone: 270 + 370
        Assert.Equal(1370, ArmorHealth.WaveHealth(270, 1100, 0));   // bucket: 270 + 1100
        Assert.Equal(490, ArmorHealth.WaveHealth(270, 0, 1100));    // door: 270 + 1100*0.2 = 490
        Assert.Equal(300, ArmorHealth.WaveHealth(270, 0, 150));     // newspaper: 270 + 30
        Assert.Equal(600, ArmorHealth.WaveHealth(500, 0, 500));     // ladder: 500 + 100
        Assert.Equal(1670, ArmorHealth.WaveHealth(270, 1400, 0));   // football
        // (double)0.2f is 0.20000000298023224 (0x6793E8); __ftol2 truncates toward zero.
        Assert.Equal(0.20000000298023224d, ArmorHealth.ShieldWaveHealthWeight);
        Assert.Equal(270, ArmorHealth.WaveHealth(270, 0, 1));       // 270.2 -> 270
        Assert.Equal(281, ArmorHealth.WaveHealth(270, 10, 6));      // 270+10+1.2 -> 281
        Assert.Equal(281, ArmorHealth.WaveHealth(270, 10, 5));      // 280 + 5*0.20000000298 = 281.0000000149 -> 281
        // Per-zombie accumulation, not a final float sum: 1+1 shield points truncate separately.
        var two = ArmorHealth.WaveHealth(0, 0, 1) + ArmorHealth.WaveHealth(0, 0, 1);
        Assert.Equal(0, two);
        Assert.Equal(2, ArmorHealth.WaveHealth(0, 0, 10));
    }
}
