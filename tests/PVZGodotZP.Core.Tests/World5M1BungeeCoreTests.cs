using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public sealed class World5M1BungeeCoreTests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void RoofSkyDropRules_MatchSourceLevelThresholdsAndGrid()
    {
        Assert.Equal(new RoofSkyDropSpec(2, 3), RoofSkyDropRules.ForLevel(41));
        Assert.Equal(new RoofSkyDropSpec(2, 3), RoofSkyDropRules.ForLevel(42));
        Assert.Equal(new RoofSkyDropSpec(3, 5), RoofSkyDropRules.ForLevel(43));
        Assert.Equal(new RoofSkyDropSpec(3, 5), RoofSkyDropRules.ForLevel(45));
        Assert.Equal(new RoofSkyDropSpec(3, 7), RoofSkyDropRules.ForLevel(46));
        Assert.Equal(new RoofSkyDropSpec(3, 7), RoofSkyDropRules.ForLevel(50));
        var cells = RoofSkyDropRules.SetupBungeeDrop();
        Assert.Equal(25, cells.Length);
        Assert.Equal(Enumerable.Range(4, 5).SelectMany(x => Enumerable.Range(0, 5).Select(y => (x, y))),
            cells.Select(c => (c.X, c.Y)));
        Assert.All(cells, c => Assert.Equal(10000, c.Weight));
        var rng = new Mt19937(20261213u);
        var pick = RoofSkyDropRules.PickWeightedIndex(Enumerable.Repeat(10000, 25).ToArray(), rng);
        Assert.InRange(pick, 0, 24);
        Assert.Equal(-1, RoofSkyDropRules.PickWeightedIndex(new[] { 0, 0 }, rng));
    }

    [Fact]
    public void CabbageSplat_Profile_IsDecodedFromSourceCabbageSplatAndKeepsTextures()
    {
        var p = ProjectileParticleCatalog.Get(ProjectileSplatKind.Cabbage);
        Assert.NotNull(p);
        Assert.Equal("CABBAGE", p!.Id);
        Assert.Equal(-38f, p.SplatOffsetX);
        Assert.Equal(23f, p.SplatOffsetY);
        Assert.Equal(4, p.SplatFrames);
        Assert.Equal(3, p.BitsFrames);
        Assert.Equal(20, p.SplatDuration);
        Assert.Equal(20, p.BitsDuration);
        Assert.Equal(6f, p.BitsCountMin);
        Assert.Equal(10f, p.BitsCountMax);
        var z = Catalog.GetProjectile("CABBAGE");
        var lob = BattleProjectile.Create(1, z, 100f, 200f, 2, 2.5f, 40, 300f, false, z.RangeFlags,
            rotationSpeed: -0.05f, velocityY: 0f, lobbedVelocityZ: -7f, lobbedAccelerationZ: 0.115f,
            lobbedRotationStart: z.LobbedRotationStart, terrain: TerrainKind.Roof, rows: 5);
        Assert.Equal(ProjectileSplatKind.Cabbage, lob.SplatKind);
        Assert.Equal(102f, ProjectileHitParticles.WorldPosition(lob.SplatKind, 140f, 210f).X);
        Assert.Equal(233f, ProjectileHitParticles.WorldPosition(lob.SplatKind, 140f, 210f).Y);
    }

    [Fact]
    public void Bungee_DataAndDamageGate_OnlyAtBottomOrGrabbingHittable()
    {
        var cat = Catalog;
        var bungee = cat.Get("Z_21");
        Assert.Equal(ActorImplementationStatus.Implemented, bungee.Status);
        Assert.Equal("Zombie_bungi", bungee.Reanim!.Body);
        Assert.Contains(bungee.Components, c => c.Type == "bungee");
        Assert.Contains(bungee.Components, c => c.Type == "walker");
        Assert.Equal(-3f, bungee.VisualRootOffsetX);
        Assert.Equal(-8f, bungee.VisualRootOffsetY);
        Assert.Equal(3000f, bungee.FindComponent("bungee")!.GetFloat("initialAltitude", 0));
        var host = new NullActorHost(0x52101u);
        var a = ActorSimulation.Spawn(cat, bungee, 9, 0f, 0f, 0, 0, true, host);
        Assert.True(a.IsBungeeZombie);
        Assert.Equal(BungeeComponent.Diving, a.BungeePhase);
        Assert.True(a.Altitude >= 3000f && a.Altitude <= 3150f);
        Assert.Equal(450, a.Health);
        Assert.False(a.BungeeDropImmune);
        Assert.False(a.ApplyDamage(40));
        Assert.Equal(450, a.Health); // Diving: EffectedByDamage 8107 false
        a.BungeeDropImmune = true;
        a.BungeePhase = BungeeComponent.AtBottom;
        Assert.False(a.ApplyDamage(40));
        Assert.Equal(450, a.Health); // GETTING_BUNGEE_DROPPED immune
        a.BungeeDropImmune = false;
        a.ApplyDamage(40);
        Assert.Equal(410, a.Health); // AT_BOTTOM/GRABBING vulnerable
        a.BungeePhase = BungeeComponent.Grabbing;
        a.ApplyDamage(40);
        Assert.Equal(370, a.Health);
    }

    [Fact]
    public void R52_Bungee_OnBungeeNotOnGround_SourceBodyRect_FreezeGate_AndBurnBurnedPhase()
    {
        var cat = Catalog;
        var plantHost = new NullActorHost(0x52001u);
        var pot = ActorSimulation.Spawn(cat, cat.Get("P_34"), 2, 40f, 0f, 0, 2, true, plantHost);
        Assert.False(PlantStackRules.IsNotOnGround(pot));
        pot.OnBungeeState = BungeeComponent.GettingGrabbed;
        Assert.False(PlantStackRules.IsNotOnGround(pot)); // source NotOnGround only RISING_WITH_BUNGEE
        pot.OnBungeeState = BungeeComponent.RisingWithBungee;
        Assert.True(PlantStackRules.IsNotOnGround(pot));

        var z21 = cat.Get("Z_21");
        Assert.Equal(-20f, z21.Melee!.BodyLeft);
        Assert.Equal(110f, z21.Melee.BodyWidth);
        Assert.Equal(22f, z21.Melee.BodyTop);
        Assert.Equal(0f, z21.Melee.AttackWidth);
        Assert.NotNull(z21.Shadow); // R52 altitude-scaled Bungee ground shadow source branch

        var host = new NullActorHost(0x52102u);
        var b = ActorSimulation.Spawn(cat, z21, 9, 400f, 300f, 2, 0, true, host);
        Assert.Equal(22f, b.BodyTopOffset);
        b.BungeePhase = BungeeComponent.Grabbing;
        b.BungeeAnimElapsed = 3;
        b.StateTimer = 42;
        b.IceTrapTicks = 300;
        b.Altitude = 0f;
        ActorSimulation.Step(b, host);
        Assert.Equal(299, b.IceTrapTicks); // shared ice counter still counts down
        Assert.Equal(3, b.BungeeAnimElapsed); // IsImmobilizied return: no animation cursor
        Assert.Equal(42, b.StateTimer); // no mPhaseCounter decrement
        Assert.Equal(BungeeComponent.Grabbing, b.BungeePhase);
        b.IceTrapTicks = 0;
        ActorSimulation.Step(b, host);
        Assert.Equal(4, b.BungeeAnimElapsed);
        Assert.Equal(41, b.StateTimer);

        var burned = ActorSimulation.Spawn(cat, z21, 10, 400f, 300f, 2, 0, true, host);
        burned.BungeePhase = BungeeComponent.Grabbing;
        Assert.True(ActorSimulation.ApplyBurn(burned, host, DamageKind.Explosion));
        Assert.True(burned.IsBurnedPhase);
        Assert.Equal(300, burned.BurnedPhaseCounter);
        Assert.False(burned.AshDeathStarted); // Bungee is burned-300, not charred corpse
        for (var i = 0; i < 300; i++) ActorSimulation.Step(burned, host);
        Assert.True(burned.RemoveRequested);
    }

    [Fact]
    public void R101_BungeePreviewCutsceneAltitude_IsFullSine0To80_At100Hz()
    {
        // R101 source PvzpAnimateCurve(200,0,counter,40,0,CURVE_SIN_WAVE): sin makes the
        // 0..80 full range (counter150->0, counter50->80, counter100->40), not 0..40.
        Assert.Equal(1f, BungeeComponent.CutsceneAltitudeFor(157));
        Assert.Equal(10f, BungeeComponent.CutsceneAltitudeFor(127));
        Assert.Equal(0f, BungeeComponent.CutsceneAltitudeFor(150));
        Assert.Equal(80f, BungeeComponent.CutsceneAltitudeFor(50));
        Assert.Equal(40f, BungeeComponent.CutsceneAltitudeFor(100));
        var range = System.Linq.Enumerable.Range(1, 199).Select(c => BungeeComponent.CutsceneAltitudeFor(c)).ToArray();
        Assert.Equal(0f, range.Min()); Assert.Equal(80f, range.Max());
        Assert.All(range, a => Assert.InRange(a, 0f, 80f));
    }
}
