using System;
using System.Linq;
using System.Reflection;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r116 world-3 step 2 (3-2): P18 SQUASH static data + pure 100Hz state-machine
/// and target/damage geometry tests, plus the 3-2 v3 migration and route assertions.
/// The real-window LevelScene/Squash/Award/wave probe is R116World3SquashProbe.</summary>
public class World3SquashR116Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance SpawnPlant(NullActorHost host, string id = "P_18", int column = 4, int row = 0, long handle = 1)
    {
        var catalog = Catalog;
        return ActorSimulation.Spawn(catalog, catalog.Get(id), handle,
            host.GetGridPixelX(column), host.GetGridPixelY(column, row), row, column, true, host);
    }

    private static ActorInstance SpawnZombie(NullActorHost host, string id, int x, int row, long handle = 2)
    {
        var catalog = Catalog;
        var zombie = ActorSimulation.Spawn(catalog, catalog.Get(id), handle, x, host.GetRowY(row), row, 0, true, host);
        zombie.AiEnabled = false; // static target; the Squash timeline is what is under test
        zombie.Phase = ActorPhase.Walking;
        host.Zombies.Add(zombie);
        return zombie;
    }

    private static void SetProp(object target, string name, object value) =>
        target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(target, value);

    private static void Step(NullActorHost host, ActorInstance plant)
    {
        host.Advance();
        ActorSimulation.Step(plant, host);
    }

    [Fact]
    public void P18_IsImplemented_WithSourceFaithfulSquashComponentData()
    {
        var squash = Catalog.Get("P_18");
        Assert.Equal("SQUASH", squash.LegacyId);
        Assert.Equal(ActorImplementationStatus.Implemented, squash.Status);
        Assert.Equal("Squash", squash.Reanim!.Body);
        Assert.Equal(0f, squash.PlantDrawHeightOffset);
        Assert.Equal(56f, squash.Shadow!.OffsetY);
        Assert.Equal("health,squash", string.Join(",", squash.Components.Select(c => c.Type)));
        var c = squash.Components.Single(x => x.Type == "squash");
        Assert.Equal(80, c.GetInt("lookTicks", -1));
        Assert.Equal(45, c.GetInt("preLaunchTicks", -1));
        Assert.Equal(50, c.GetInt("risingTicks", -1));
        Assert.Equal(10, c.GetInt("fallingTicks", -1));
        Assert.Equal(5, c.GetInt("impactAtTimer", -1));
        Assert.Equal(100, c.GetInt("doneFallingTicks", -1));
        Assert.Equal(120, c.GetInt("jumpHeight", -1));
        Assert.Equal(8, c.GetInt("landingOffsetY", -1));
        Assert.Equal(20, c.GetInt("attackOffsetX", -1));
        Assert.Equal(45, c.GetInt("attackWidth", -1));
        Assert.Equal(80, c.GetInt("attackHeight", -1));
        Assert.Equal(1800, c.GetInt("damage", -1));
        Assert.Equal(18, c.GetInt("damageFlagsRaw", -1)); // HitsShieldAndBody|DoesntLeaveBody
        Assert.Equal(13, c.GetInt("damageRangeFlags", -1)); // Ground|Submerged|Dog (no OffGround)
        Assert.Equal(70, c.GetInt("nonEatingRange", -1));
        Assert.Equal(110, c.GetInt("eatingRange", -1));
        Assert.Equal(30, c.GetInt("leadTicks", -1));
        Assert.Equal("anim_lookleft", c.GetString("lookLeftAnimation", ""));
        Assert.Equal("anim_lookright", c.GetString("lookRightAnimation", ""));
        Assert.Equal("anim_jumpup", c.GetString("jumpUpAnimation", ""));
        Assert.Equal("anim_jumpdown", c.GetString("jumpDownAnimation", ""));
        Assert.Equal(24f, c.GetFloat("lookRateFps", 0f));
        Assert.Equal(24f, c.GetFloat("jumpUpRateFps", 0f));
        Assert.Equal(60f, c.GetFloat("jumpDownRateFps", 0f));
        Assert.Equal("squash_hmm", c.GetString("lookCue", ""));
        Assert.Equal("thump", c.GetString("landCue", ""));
        Assert.Equal("splat", c.GetString("waterLandCue", ""));
        Assert.Equal("zombiesplash", c.GetString("waterSplashCue", ""));
        Assert.Equal("dust_squash", c.GetString("landParticle", ""));
        Assert.Equal(40, c.GetInt("landParticleOffsetX", -1));
        Assert.Equal(80, c.GetInt("landParticleOffsetY", -1));
        Assert.Equal(69, c.GetInt("roofLandParticleOffsetY", -1));
        Assert.Equal(4, c.GetInt("landParticleZOffset", -1));
        Assert.Equal("pool_splash", c.GetString("waterLandParticle", ""));
        Assert.True(ParticleCatalog.TryGet("dust_squash", out _));
        Assert.True(ParticleCatalog.TryGet("pool_splash", out _));
        // Both Squash sounds are original Foley table rows [40,41] (shared board RNG path).
        Assert.Equal(FoleyCueTable.Thump, FoleyCueTable.Get("thump").FoleyType);
        Assert.Equal(FoleyCueTable.SquashHmm, FoleyCueTable.Get("squash_hmm").FoleyType);
        Assert.Equal(new[] { "squash_hmm.ogg", "squash_hmm.ogg", "squash_hmm2.ogg" },
            FoleyCueTable.Get("squash_hmm").Candidates);
        Assert.Equal(2f, FoleyCueTable.Get("squash_hmm").PitchRange);
        Assert.Equal(2f, FoleyCueTable.Get("thump").PitchRange);
        // Only Z_08 football carries the source -20 damage overlap threshold and +60 target inset.
        var football = Catalog.Get("Z_08").Melee!;
        Assert.Equal(-20f, football.SquashOverlapThreshold);
        Assert.Equal(60f, football.SquashTargetShift);
        Assert.All(Catalog.Zombies.Where(z => z.Id != "Z_08"), z =>
            Assert.Equal(0f, z.Melee?.SquashOverlapThreshold ?? 0f));
    }

    [Theory]
    [InlineData(459, true)]   // ordinary body left 495, attack right 425: range 70 inclusive
    [InlineData(460, false)]  // range 71
    [InlineData(302, true)]   // body right 380 == attack left 380 (facing gate inclusive)
    [InlineData(301, false)]  // body right 379 < attack left: overlap 1 but walking away fails
    public void TriggerRange_NonEating_MatchesSource70pxAndFacingGate(int zombieX, bool expectTrigger)
    {
        var host = new NullActorHost(0x116u + (uint)zombieX);
        var plant = SpawnPlant(host);
        var zombie = SpawnZombie(host, "Z_01", zombieX, 0);
        zombie.Speed = 0f;
        Step(host, plant);
        Assert.Equal(expectTrigger, plant.State == SquashComponent.StateLook);
        Assert.Equal(expectTrigger, plant.TargetHandle == zombie.Handle);
        Assert.Equal(expectTrigger ? 80 : 0, plant.StateTimer);
    }

    [Theory]
    [InlineData(499, true)]   // range 110 inclusive while eating
    [InlineData(500, false)]  // range 111
    public void TriggerRange_EatingEnemyUsesSource110px(int zombieX, bool expectTrigger)
    {
        var host = new NullActorHost(0x216u + (uint)zombieX);
        var plant = SpawnPlant(host);
        var zombie = SpawnZombie(host, "Z_01", zombieX, 0);
        zombie.Phase = ActorPhase.Attacking;
        zombie.Speed = 0.3f;
        Step(host, plant);
        Assert.Equal(expectTrigger, plant.State == SquashComponent.StateLook);
        Assert.Equal(expectTrigger, plant.TargetHandle == zombie.Handle);
    }

    [Fact]
    public void Eligibility_ExcludesHeadlessMindControlledAndOffGroundVaulting()
    {
        foreach (var mutation in new[] { "headless", "mindcontrolled", "vaulting" })
        {
            var host = new NullActorHost(0x316u + (uint)mutation.Length);
            var plant = SpawnPlant(host);
            var zombie = SpawnZombie(host, "Z_01", 420, 0);
            if (mutation == "headless") SetProp(zombie, "HeadDropped", true);
            else if (mutation == "mindcontrolled") SetProp(zombie, "MindControlled", true);
            else zombie.Phase = ActorPhase.Vaulting;
            Step(host, plant);
            Assert.Equal(SquashComponent.StateNotReady, plant.State);
            Assert.Equal(0, plant.TargetHandle);
        }
        // Pre-vault is only allowed before the attack rect's left edge (mX+20=380).
        var preHost = new NullActorHost(0x317u);
        var prePlant = SpawnPlant(preHost);
        var pre = SpawnZombie(preHost, "Z_05", 340, 0);
        pre.InPreVaultPhase = true;
        pre.Vaulted = false;
        Assert.True(SquashTargetRules.ZombieRectLeft(pre) < 380);
        Step(preHost, prePlant);
        Assert.Equal(SquashComponent.StateLook, prePlant.State);
        var lateHost = new NullActorHost(0x318u);
        var latePlant = SpawnPlant(lateHost);
        var late = SpawnZombie(lateHost, "Z_05", 420, 0);
        late.InPreVaultPhase = true;
        late.Vaulted = false;
        Step(lateHost, latePlant);
        Assert.Equal(SquashComponent.StateNotReady, latePlant.State);
    }

    [Fact]
    public void TargetHandleLock_BeatsACloserZombie_AndDyingTargetRetargetsOnlyAtPreLaunchEnd()
    {
        var host = new NullActorHost(0x416u);
        var plant = SpawnPlant(host);
        var first = SpawnZombie(host, "Z_01", 420, 0, 2);
        var second = SpawnZombie(host, "Z_01", 459, 0, 3);
        first.Speed = 0f;
        second.Speed = 0f;
        Step(host, plant);
        Assert.Equal(first.Handle, plant.TargetHandle);
        second.X = 380f; // now much closer, but the original mTargetZombieID wins if valid
        for (var step = 2; step <= 125; step++) Step(host, plant);
        Assert.Equal(SquashComponent.StatePreLaunch, plant.State);
        Assert.Equal(first.Handle, plant.TargetHandle);
        Step(host, plant); // step 126: aim once more at launch
        Assert.Equal(SquashComponent.StateRising, plant.State);
        Assert.Equal(first.Handle, plant.TargetHandle);
        Assert.Equal(437, plant.SquashTargetX); // first at 420: centre(420+36+21)-40

        var dieHost = new NullActorHost(0x417u);
        var diePlant = SpawnPlant(dieHost);
        var doomed = SpawnZombie(dieHost, "Z_01", 420, 0, 2);
        var other = SpawnZombie(dieHost, "Z_01", 459, 0, 3);
        doomed.Speed = 0f; other.Speed = 0f;
        Step(dieHost, diePlant);
        Assert.Equal(doomed.Handle, diePlant.TargetHandle);
        doomed.RequestRemove(); // dies during LOOK/PRE_LAUNCH; original keeps stale target id
        for (var step = 2; step <= 125; step++) Step(dieHost, diePlant);
        Assert.Equal(SquashComponent.StatePreLaunch, diePlant.State);
        Step(dieHost, diePlant);
        Assert.Equal(SquashComponent.StateRising, diePlant.State);
        Assert.Equal(476, diePlant.SquashTargetX); // other at 459: centre(459+57)-40
    }

    [Fact]
    public void ZombieTargetLeadX_UsesChilledAndEatingState_FromSourceFormula()
    {
        var host = new NullActorHost(0x516u);
        var zombie = SpawnZombie(host, "Z_01", 401, 0);
        zombie.Speed = 0.3f;
        zombie.ChilledTicks = 0;
        // Integer body rect [437,479], centre 437+42/2=458.
        Assert.Equal(458f, SquashTargetRules.ZombieTargetLeadX(zombie, 0f));
        Assert.Equal(458f - 9f, SquashTargetRules.ZombieTargetLeadX(zombie, 30f), 4);
        zombie.ChilledTicks = 10;
        Assert.Equal(458f - 9f * zombie.ChillSpeedFactor, SquashTargetRules.ZombieTargetLeadX(zombie, 30f), 4);
        zombie.Phase = ActorPhase.Attacking;
        Assert.Equal(458f, SquashTargetRules.ZombieTargetLeadX(zombie, 30f));
    }

    [Fact]
    public void LandTimeline_ExactTickBoundaries_ClipsShakeParticleAndOneShotRemoval()
    {
        var host = new NullActorHost(0x616u);
        var plant = SpawnPlant(host);
        var zombie = SpawnZombie(host, "Z_01", 420, 0);
        zombie.Speed = 0f;
        Assert.Equal(SquashComponent.StateNotReady, plant.State);
        Assert.False(plant.SquashDamageApplied);
        Step(host, plant);
        Assert.Equal(SquashComponent.StateLook, plant.State);
        Assert.Equal(80, plant.StateTimer);
        Assert.Equal(437, plant.SquashTargetX);
        Assert.False(plant.SquashLookLeft);
        Assert.Equal(1, host.Cues.Count(c => c == "squash_hmm"));
        Assert.Equal(0, host.SquashDamageRequests.Count);
        for (var step = 2; step <= 80; step++) Step(host, plant);
        Assert.Equal(SquashComponent.StateLook, plant.State);
        Assert.Equal(1, plant.StateTimer);
        Step(host, plant); // 81
        Assert.Equal(SquashComponent.StatePreLaunch, plant.State);
        Assert.Equal(45, plant.StateTimer);
        for (var step = 82; step <= 125; step++) Step(host, plant);
        Assert.Equal(SquashComponent.StatePreLaunch, plant.State);
        Assert.Equal(1, plant.StateTimer);
        Step(host, plant); // 126
        Assert.Equal(SquashComponent.StateRising, plant.State);
        Assert.Equal(50, plant.StateTimer);
        Assert.Equal(4, plant.SquashTargetColumn);
        Assert.Equal(88, plant.SquashLandingY); // GridToPixelY(col4,row0 Day)=80 + 8
        Assert.Equal(360f, plant.X);
        Assert.Equal(80f, plant.Y);
        for (var step = 127; step <= 175; step++)
        {
            Step(host, plant);
            var timer = 176 - step;
            Assert.Equal(SquashComponent.StateRising, plant.State);
            Assert.Equal(timer, plant.StateTimer);
            Assert.Equal(SquashComponent.AnimateCurveInt(50, 20, timer, 360, 437, true), plant.X);
            Assert.Equal(SquashComponent.AnimateCurveInt(50, 20, timer, 80, -32, true), plant.Y);
            if (step == 156) { Assert.Equal(20, timer); Assert.Equal(437f, plant.X); Assert.Equal(-32f, plant.Y); }
        }
        Step(host, plant); // 176: apex hold ends -> jumpdown/fall
        Assert.Equal(SquashComponent.StateFalling, plant.State);
        Assert.Equal(10, plant.StateTimer);
        Assert.Equal(437f, plant.X);
        Assert.Equal(-32f, plant.Y);
        for (var step = 177; step <= 180; step++)
        {
            Step(host, plant);
            Assert.Equal(SquashComponent.StateFalling, plant.State);
            Assert.Equal(9 - (step - 177), plant.StateTimer);
            Assert.Equal(SquashComponent.AnimateCurveInt(10, 0, 10 - (step - 176), -32, 88, false), plant.Y);
            Assert.Equal(0, host.SquashDamageRequests.Count);
        }
        Step(host, plant); // 181: timer 5 = source DoSquashDamage tick
        Assert.Equal(5, plant.StateTimer);
        Assert.Equal(28f, plant.Y); // linear midpoint -32..88
        Assert.True(plant.SquashDamageApplied);
        var spec = Assert.Single(host.SquashDamageRequests);
        Assert.Equal(plant.Handle, spec.SourceHandle);
        Assert.Equal(0, spec.Row);
        Assert.Equal(457f, spec.AttackLeft);
        Assert.Equal(502f, spec.AttackRight);
        Assert.Equal(1800, spec.Damage);
        Assert.Equal(DamageFlags.HitsShieldAndBody | DamageFlags.DoesntLeaveBody, spec.Flags);
        Assert.Equal((DamageRangeFlags)13, spec.RangeFlags);
        Assert.Equal(270, zombie.Health); // Z_01 max body health; NullActorHost records only, real bridge applies
        for (var step = 182; step <= 185; step++) { Step(host, plant); Assert.True(plant.IsAlive); }
        Step(host, plant); // 186: land
        Assert.Equal(SquashComponent.StateDoneFalling, plant.State);
        Assert.Equal(100, plant.StateTimer);
        Assert.Equal(88f, plant.Y);
        Assert.True(plant.IsAlive);
        Assert.Equal(1, host.SquashDamageRequests.Count);
        Assert.Equal((1, 4, 12), Assert.Single(host.ScreenShakeRequests));
        Assert.Equal(1, host.Cues.Count(c => c == "thump"));
        Assert.Equal(0, host.Cues.Count(c => c == "splat"));
        var particle = host.Events.Last(e => e.Type == ActorEventType.Particle);
        Assert.Equal("dust_squash", particle.Text);
        Assert.Equal(477f, particle.X); // actor.X437 + 40
        Assert.Equal(168f, particle.Y); // actor.Y88 + 80
        Assert.Equal(RowBandZ.Dust(plant.Row), particle.A);
        Step(host, plant); // 187
        Assert.Equal(99, plant.StateTimer);
        for (var step = 188; step <= 285; step++) { Step(host, plant); Assert.True(plant.IsAlive); }
        Assert.Equal(1, plant.StateTimer);
        Step(host, plant); // 286: Die() after 100 DONE_FALLING ticks
        Assert.False(plant.IsAlive);
        Assert.Equal(SquashComponent.StateDoneFalling, plant.State);
        Assert.Equal(1, host.SquashDamageRequests.Count);
        Assert.Equal(1, host.Cues.Count(c => c == "thump"));
    }

    [Fact]
    public void R86_RoofSquashLandingDust_UsesRoofOffset69_AndNonRoofStill80()
    {
        static ActorEvent LandParticleFrom(TerrainKind terrain, string particleName)
        {
            var host = new NullActorHost(0x8610u + (uint)terrain) { Terrain = terrain };
            var plant = SpawnPlant(host, column: 4, row: 0);
            var zombie = SpawnZombie(host, "Z_01", 420, 0);
            zombie.Speed = 0f;
            var guard = 0;
            while (plant.State != SquashComponent.StateDoneFalling && guard++ < 300) Step(host, plant);
            Assert.Equal(SquashComponent.StateDoneFalling, plant.State);
            var particle = host.Events.Last(e => e.Type == ActorEventType.Particle);
            Assert.Equal(particleName, particle.Text);
            return particle;
        }
        // Source Plant.cpp 1569-1570: aOffsetY = StageHasRoof() ? 69 : 80 at the land tick.
        var roofPlantHost = new NullActorHost(0x8611u) { Terrain = TerrainKind.Roof };
        var roofPlant = SpawnPlant(roofPlantHost, column: 4, row: 0);
        var roofZombie = SpawnZombie(roofPlantHost, "Z_01", 420, 0); roofZombie.Speed = 0f;
        var roofGuard = 0; while (roofPlant.State != SquashComponent.StateDoneFalling && roofGuard++ < 300) Step(roofPlantHost, roofPlant);
        Assert.Equal(SquashComponent.StateDoneFalling, roofPlant.State);
        var roofDust = roofPlantHost.Events.Last(e => e.Type == ActorEventType.Particle);
        Assert.Equal("dust_squash", roofDust.Text);
        Assert.Equal(roofPlant.X + 40f, roofDust.X);
        Assert.Equal(roofPlant.Y + 69f, roofDust.Y);
        Assert.NotEqual(roofPlant.Y + 80f, roofDust.Y);
        Assert.Equal(RowBandZ.Dust(roofPlant.Row), roofDust.A);

        var dayPlantHost = new NullActorHost(0x8612u) { Terrain = TerrainKind.Day };
        var dayPlant = SpawnPlant(dayPlantHost, column: 4, row: 0);
        var dayZombie = SpawnZombie(dayPlantHost, "Z_01", 420, 0); dayZombie.Speed = 0f;
        var dayGuard = 0; while (dayPlant.State != SquashComponent.StateDoneFalling && dayGuard++ < 300) Step(dayPlantHost, dayPlant);
        Assert.Equal(SquashComponent.StateDoneFalling, dayPlant.State);
        var dayDust = dayPlantHost.Events.Last(e => e.Type == ActorEventType.Particle);
        Assert.Equal("dust_squash", dayDust.Text);
        Assert.Equal(dayPlant.X + 40f, dayDust.X);
        Assert.Equal(dayPlant.Y + 80f, dayDust.Y);
        Assert.NotEqual(dayPlant.Y + 69f, dayDust.Y);
    }

    [Fact]
    public void WaterLanding_RemovesAtLandingTick_WithPoolSplashAndNoGroundHold()
    {
        var host = new NullActorHost(0x716u) { Terrain = TerrainKind.Pool };
        var plant = SpawnPlant(host, column: 5, row: 2);
        var zombie = SpawnZombie(host, "Z_01", 500, 2);
        zombie.Speed = 0f;
        Assert.Equal(440, plant.SquashStartX);
        Assert.Equal(250, plant.SquashStartY); // GridToPixelY(5,row2,Pool)=80+2*85
        Assert.True(host.IsWaterRow(2));
        for (var step = 1; step <= 125; step++) Step(host, plant);
        Assert.Equal(SquashComponent.StatePreLaunch, plant.State);
        Step(host, plant); // 126
        Assert.Equal(SquashComponent.StateRising, plant.State);
        Assert.Equal(5, plant.SquashTargetColumn);
        Assert.Equal(258, plant.SquashLandingY); // gridY250+8
        Assert.Equal(517, plant.SquashTargetX); // centre(500+36+21)-40
        for (var step = 127; step <= 180; step++) Step(host, plant);
        Assert.Equal(SquashComponent.StateFalling, plant.State);
        Assert.Equal(6, plant.StateTimer);
        Assert.True(plant.IsAlive);
        Step(host, plant); // 181 damage
        Assert.Equal(1, host.SquashDamageRequests.Count);
        Assert.Equal(517f, plant.X);
        Assert.Equal(198f, plant.Y); // midpoint 138..258
        for (var step = 182; step <= 185; step++) { Step(host, plant); Assert.True(plant.IsAlive); }
        Assert.Equal(1, plant.StateTimer);
        Step(host, plant); // 186: original IsPoolSquare branch -> Die() at landing
        Assert.Equal(517f, plant.X);
        Assert.Equal(258f, plant.Y);
        Assert.True(plant.SquashRemovedOnWaterLanding);
        Assert.False(plant.IsAlive);
        Assert.Equal(SquashComponent.StateFalling, plant.State);
        Assert.Equal(0, host.ScreenShakeRequests.Count);
        Assert.Equal(0, host.Cues.Count(c => c == "thump"));
        Assert.Equal(new[] { "squash_hmm", "splat", "zombiesplash" }, host.Cues.ToArray());
        // r118 residual-b B-01: Plant.cpp 1556 AddReanimation(REANIM_SPLASH) at (mX-11,mY+20),
        // renderOrder+1 -> SplashRequest (no pool_splash particle stand-in any more).
        Assert.Single(host.SplashRequests);
        Assert.Equal((506f, 278f, RowBandZ.Particle(2), 1f, 1f), host.SplashRequests[0]);
    }

    [Fact]
    public void DamageGeometry_StrictOverlap_FootballThresholdMinus20_OutOfRowAndVaultingExcluded()
    {
        var host = new NullActorHost(0x816u);
        var normalEdge = SpawnZombie(host, "Z_01", 465, 0, 10); // body [501,543]: overlap 1
        var normalOut = SpawnZombie(host, "Z_01", 466, 0, 11);   // body [502,544]: overlap 0
        var footballIn = SpawnZombie(host, "Z_08", 470, 0, 12);  // body [520,577]: overlap -18
        var footballOut = SpawnZombie(host, "Z_08", 472, 0, 13); // body [522,579]: overlap -20
        var otherRow = SpawnZombie(host, "Z_01", 465, 1, 14);
        var vaulting = SpawnZombie(host, "Z_05", 465, 0, 15);
        vaulting.Phase = ActorPhase.Vaulting;
        var spec = new SquashDamageSpec(1, 0, 457f, 502f, 1800);
        Assert.True(SquashTargetRules.HitsForDamage(in spec, normalEdge));
        Assert.False(SquashTargetRules.HitsForDamage(in spec, normalOut));
        Assert.True(SquashTargetRules.HitsForDamage(in spec, footballIn));
        Assert.False(SquashTargetRules.HitsForDamage(in spec, footballOut));
        Assert.False(SquashTargetRules.HitsForDamage(in spec, otherRow));
        Assert.False(SquashTargetRules.HitsForDamage(in spec, vaulting));
        // Source DoSquashDamage does not require a head; only living, reach, row and overlap.
        SetProp(normalEdge, "HeadDropped", true);
        Assert.True(SquashTargetRules.HitsForDamage(in spec, normalEdge));
        // The source scan excludes TangleKelp-grabbed zombies, Snorkel/Dolphin/Bobsled
        // special phases; those actors/components are not implemented until later world-3 steps.
    }

    [Fact]
    public void Blink_NotOnGroundGuardResetsPreRollButDoesNotAttachClip_AndIdleStillBlinks()
    {
        var airHost = new NullActorHost(0x916u);
        var airPlant = SpawnPlant(airHost);
        airPlant.State = SquashComponent.StateFalling;
        airPlant.StateTimer = 5;
        airPlant.PlantBlink!.Countdown = 1;
        var before = airHost.Rng.Clone();
        var expectedPreRoll = 400 + before.NextBelow(400);
        Step(airHost, airPlant);
        Assert.False(airPlant.PlantBlink.Active);
        Assert.Equal(0, airPlant.PlantBlink.StartedBlinks);
        Assert.Equal(expectedPreRoll, airPlant.PlantBlink.Countdown);
        Assert.Equal(before.StateHash(), airHost.Rng.StateHash()); // only the pre-roll token
        var idleHost = new NullActorHost(0x917u);
        var idlePlant = SpawnPlant(idleHost);
        idlePlant.PlantBlink!.Countdown = 1;
        Step(idleHost, idlePlant);
        Assert.True(idlePlant.PlantBlink.Active);
        Assert.Equal(1, idlePlant.PlantBlink.StartedBlinks);
        Assert.Equal("anim_blink", idlePlant.PlantBlink.ActiveAnimation);
        Assert.Equal(5, idlePlant.PlantBlink.ActiveFrames);
        Assert.Equal(34, idlePlant.PlantBlink.ActiveDurationTicks); // ceil(5/15*100)
        Assert.Equal(SquashComponent.StateNotReady, idlePlant.State);
    }

    [Fact]
    public void Level32_V3Migration_KeepsOriginalPoolCardsWavesRewardAndOnly33PlusStayPending()
    {
        var data = Data;
        var def = data.GetLevel(22).Definition;
        Assert.Equal("3-2", def.Id);
        Assert.Equal(3, def.SchemaVersion);
        Assert.True(def.Capabilities?.LevelScene == true);
        Assert.Equal("pool", def.Terrain.Kind);
        Assert.Equal(6, def.Terrain.Rows);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, def.Terrain.PlayableRows.ToArray());
        Assert.Equal(50, def.StartingSun);
        Assert.True(def.CoinDropEnabled);
        Assert.Equal(1800, def.FirstCountdownReplay);
        Assert.Equal("chooser", def.SeedBank.Mode);
        Assert.Equal(10, def.SeedBank.Capacity);
        Assert.Equal(6, def.SeedBank.Chooser!.Required);
        Assert.Equal(18, def.SeedBank.Chooser.Pool.Count);
        Assert.Equal("SQUASH", def.SeedBank.Chooser.Pool[^1]);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "NEWSPAPER_ZOMBIE", "FOOTBALL_ZOMBIE" }, def.AllowedZombies.ToArray());
        Assert.Equal("background3.jpg", def.Background!.Texture);
        Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal(0, def.Background.OffsetY);
        Assert.Equal(0, def.Background.CameraX);
        Assert.Equal("background3.jpg", def.Presentation.Background);
        Assert.Equal(-220, def.Presentation.BackgroundOffsetX);
        Assert.Equal(6, def.Presentation.SeedBankSlots);
        Assert.True(def.Presentation.ShowShovel);
        Assert.Equal("gameover_1_2.png", def.Presentation.GameOverArt);
        Assert.Equal(8380, def.Intro!.DurationTicks);
        Assert.Equal(new[] { -220f, -220f, 380f, 380f, 0f }, def.Intro.Camera.Keyframes.Select(k => k.X).ToArray());
        Assert.Equal("easeInOut", def.Intro.Camera.Easing);
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_03", "Z_06", "Z_08" }, def.Intro.StreetZombies!.Types.ToArray());
        Assert.All(def.Intro.StreetZombies!.Types, id => Assert.Equal(ActorImplementationStatus.Implemented, Catalog.Get(id).Status));
        Assert.Equal(550, def.Lawn!.MowerEntryTicks);
        Assert.Empty(def.Lawn.SodRows);
        Assert.True(def.ReadySetPlant!.Enabled);
        Assert.Equal(1830, def.ReadySetPlant.DurationTicks);
        Assert.Equal("readysetplant.ogg", def.ReadySetPlant.Cue);
        Assert.Equal("3-3", def.NextLevel);
        Assert.Equal(new[] { "THREEPEATER" }, def.Reward!.Seeds.ToArray());
        Assert.Equal(0, def.Reward.Money);
        Assert.Equal("You got a new plant!", def.Reward.Text);
        Assert.Null(def.Graves);
        Assert.Null(def.CoinDropRule);
        Assert.Equal(20, def.Waves.Count);
        Assert.Equal(1800, def.Waves.FirstCountdown);
        var points = def.Waves.Points!;
        Assert.Equal(20, points.Budgets.Count);
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 4, 4, 5, 5, 5, 6, 6, 6, 7, 0 },
            points.Budgets.Select(b => b.SpendBudget).ToArray());
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 7, 7 },
            points.Budgets.Select(b => b.BasePoints).ToArray());
        Assert.Equal(new[] { 9, 19 }, points.FlagWaves.ToArray());
        Assert.True(points.Budgets[9].IsFlag);
        Assert.Equal(new[] { "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" },
            points.Budgets[9].ForcedZombies.ToArray());
        Assert.Empty(points.Budgets[9].MissingZombies);
        Assert.True(points.Budgets[19].IsFlag);
        Assert.Equal(new[] { "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" },
            points.Budgets[19].ForcedZombies.ToArray());
        Assert.Equal(new[] { "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "NEWSPAPER_ZOMBIE", "FOOTBALL_ZOMBIE" },
            points.Budgets[19].MissingZombies.ToArray());
        Assert.Equal(0, points.Budgets[19].SpendBudget);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(18, plan.ChooserPoolSeedIndices.Count);
        Assert.Equal(data.GetPlant("SQUASH").SeedIndex, plan.ChooserPoolSeedIndices[^1]);
        Assert.Equal(6, plan.ChooserRequired);
        Assert.Equal(20, plan.Waves.WaveCount);
        Assert.Equal(new[] { 9, 19 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        Assert.Equal(8, plan.Waves.Points.Budgets[19].ForcedZombieTypeIndices.Count);
        Assert.Equal(4, plan.Waves.Points.Budgets[19].MissingZombieTypeIndices.Count);
        Assert.Equal(6, plan.Rows);
        Assert.Equal("SQUASH", Catalog.Get("P_18").LegacyId);
        Assert.Equal(ActorImplementationStatus.Implemented, Catalog.Get("P_18").Status);
        // r116 3-3: P_19 THREEPEATER is implemented (multi-head shooter); Award card keeps all three heads.
        Assert.Equal(ActorImplementationStatus.Implemented, Catalog.Get("P_19").Status);
        var threeCard = CardCatalog.LoadEmbedded(Data).Get("THREEPEATER");
        Assert.Equal(new[] { "anim_head_idle1", "anim_head_idle3", "anim_head_idle2" }, threeCard.ExtraAnimations.ToArray());
        Assert.True(LevelSceneRoute.IsImplemented("3-1", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-2", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-3", data));
        // r116 3-10: 3-1..3-10 are routed; 4-1 remains legacy pending.
        Assert.True(LevelSceneRoute.IsImplemented("3-4", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-5", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-6", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-7", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-8", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-9", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-10", data));
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(42).Definition, data)); // R93: 5-2 opened
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(43).Definition, data)); // W5 M3: 5-3 opened
        var final510 = data.GetLevel(50).Definition;
        Assert.Equal(3, final510.SchemaVersion); Assert.NotEqual(true, final510.Capabilities?.LevelScene);
        Assert.NotNull(LevelSceneRoute.GetUnsupportedReason(final510, data));
        for (var index = 50; index <= 50; index++) Assert.False(LevelSceneRoute.IsImplemented(data.GetLevel(index).Definition, data));
    }
}
